using CyrodiilRP.Data;
using CyrodiilRP.Data.Notebooks;
using CyrodiilRP.Server.Economy;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Serverside.Books;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Notebooks;

// The notebooks: each a custom item of its own, named by its title, whose text the game shows when it is read. Every
// change is written to the database first, so a restart defines them all again with their text. Whoever carries a
// notebook may write in it. Runs on the update thread.
[Service]
internal sealed partial class Notebooks(
    Persistence persistence,
    ICustomItems customItems,
    IBookTexts bookTexts,
    IBookPictures pictures,
    IEntities entities,
    Inventories inventories,
    Wallet wallet,
    RpConfig config,
    Timers timers,
    Fire fire,
    Callbacks callbacks,
    SystemClock clock,
    ILogger logger)
{
    private const string LoadJob = "notebooks.load";
    private const string CreateJob = "notebooks.create";
    private const string WriteJob = "notebooks.write";
    private const string GiveJob = "notebooks.give";
    private const string GivenEvent = "notebooks.given";

    private static readonly TimeSpan LoadRetry = TimeSpan.FromSeconds(10);

    // A new notebook's item is made on the tick after it is defined, so it is handed over once it is there.
    private static readonly TimeSpan GiveRetry = TimeSpan.FromMilliseconds(200);
    private const int GiveAttempts = 25;

    private readonly NotebookRegistry _registry = new();

    // A new notebook reached its buyer's pack.
    public event Action<PlayerId, NotebookRecord>? Given;

    public NotebookSettings Settings => config.Notebooks;

    public bool IsLoaded => _registry.IsLoaded;

    private void Start() => Load();

    private void Load() => fire.Run(LoadJob, LoadAsync);

    private async Task LoadAsync()
    {
        List<Notebook> rows;
        try
        {
            rows = await persistence.Reader.RunAsync(NotebookBook.LoadAllAsync);
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The notebooks could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, LoadRetry.TotalSeconds);
            timers.RunAfter(LoadJob, LoadRetry, Load);
            return;
        }

        var notebooks = new List<NotebookRecord>();
        foreach (var row in rows)
        {
            var notebook = new NotebookRecord(row.Id, row.Title, row.Text);
            if (NotebookRules.CheckTitle(notebook.Title, Settings) != NotebookVerdict.Accepted
                || NotebookRules.CheckText(notebook.Text, Settings) != NotebookVerdict.Accepted)
            {
                logger.LogError("[CyrodiilRP] Notebook #{Notebook} in the database breaks the notebook rules; it is left out until it is fixed.", row.Id);
                continue;
            }

            Show(notebook);
            notebooks.Add(notebook);
        }

        _registry.Load(notebooks);
        logger.LogInformation("[CyrodiilRP] {Count} notebooks are in the world.", notebooks.Count);
    }

    // The notebooks the player carries, by the order of their items in the inventory.
    public IReadOnlyList<NotebookRecord> ListCarried(PlayerId player)
    {
        if (!entities.TryLookup(player, out MainCharacter main))
            return [];

        var inventory = EntityHandle.Of(main).As<Equipment>();
        var carried = new List<NotebookRecord>();
        for (var i = 0; i < inventory.ItemsCount; i++)
        {
            if (customItems.TryFind(inventory.GetItems(i).FormId, out var item) && NotebookRules.TryReadId(item.Key, out var id)
                && _registry.TryFind(id, out var notebook) && !carried.Contains(notebook))
                carried.Add(notebook);
        }

        return carried;
    }

    // Charges the price, then writes, defines and hands over the notebook. The answer comes back on the update thread.
    public void Create(PlayerId player, long characterId, string title, Action<NotebookVerdict, NotebookRecord?> answer)
    {
        title = NotebookRules.CleanTitle(title);
        if (Check(NotebookRules.CheckTitle(title, Settings)) is { } refused)
        {
            answer(refused, null);
            return;
        }

        if (!wallet.TryCount(player, out var gold) || gold < Settings.Price || (Settings.Price > 0 && !wallet.TryTake(player, Settings.Price)))
        {
            answer(NotebookVerdict.Poor, null);
            return;
        }

        fire.Run(CreateJob, async () =>
        {
            var now = clock.UtcNow;
            var row = new Notebook { Title = title, Text = "", CreatedBy = characterId, CreatedAt = now, WrittenBy = characterId, WrittenAt = now };
            long id;
            try
            {
                id = await persistence.Writer.EnqueueAsync(CreateJob, (db, ct) => NotebookBook.AddAsync(db, row, ct));
            }
            catch (Exception exception)
            {
                var refunded = Settings.Price == 0 || wallet.TryGive(player, Settings.Price);
                logger.LogError(exception, "[CyrodiilRP] A notebook titled {Title} could not be written for {Player} (refunded: {Refunded}).",
                    title, player, refunded);
                answer(NotebookVerdict.NotReady, null);
                return;
            }

            var notebook = new NotebookRecord(id, title, "");
            _registry.Put(notebook);
            Show(notebook);
            GiveWhenMade(player, notebook, GiveAttempts);
            answer(NotebookVerdict.Accepted, notebook);
        });
    }

    // Only while the writer carries it. The answer comes back on the update thread.
    public void Write(PlayerId player, long characterId, long id, string text, Action<NotebookVerdict, NotebookRecord?> answer)
    {
        text = NotebookRules.CleanText(text);
        if (!_registry.TryFind(id, out var notebook) || !ListCarried(player).Contains(notebook))
        {
            answer(IsLoaded ? NotebookVerdict.NotCarried : NotebookVerdict.NotReady, null);
            return;
        }

        if ((Check(NotebookRules.CheckText(text, Settings)) ?? Check(NotebookRules.CheckPictures(text, Settings))) is { } refused)
        {
            answer(refused, null);
            return;
        }

        text = NotebookRules.MarkScratches(notebook.Text, text);
        var change = NotebookRules.CompareAsPaper(notebook.Text, text);
        if (change.ChangesPicture)
        {
            answer(NotebookVerdict.PictureChanged, null);
            return;
        }

        // Without the tools, or past the most a writing scratches off, the change does not take, and the writer is told
        // it was written down as ever: what it takes is for players to find out
        if (!CanWrite(player, change))
        {
            answer(NotebookVerdict.Accepted, notebook);
            return;
        }

        fire.Run(WriteJob, async () =>
        {
            bool written;
            try
            {
                written = await persistence.Writer.EnqueueAsync(WriteJob,
                    (db, ct) => NotebookBook.WriteAsync(db, id, text, characterId, clock.UtcNow, ct));
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "[CyrodiilRP] The text of notebook #{Notebook} could not be written for {Player}.", id, player);
                answer(NotebookVerdict.NotReady, null);
                return;
            }

            if (!written)
            {
                logger.LogError("[CyrodiilRP] Notebook #{Notebook} is in memory but not in the database.", id);
                answer(NotebookVerdict.NotReady, null);
                return;
            }

            var changed = notebook with { Text = text };
            _registry.Put(changed);
            Show(changed);
            answer(NotebookVerdict.Accepted, changed);
        });
    }

    private bool CanWrite(PlayerId player, NotebookChange change)
    {
        if (change.Scratched > Settings.MaxScratches)
            return false;
        if (change.Written == 0 && change.Scratched == 0)
            return true;
        if (!entities.TryLookup(player, out MainCharacter main))
            return false;

        var inventory = EntityHandle.Of(main).As<Equipment>();
        return (change.Written == 0 || (Carries(inventory, NotebookRules.Quill) && Carries(inventory, NotebookRules.Inkwell)))
               && (change.Scratched == 0 || Carries(inventory, NotebookRules.Knife));
    }

    private static bool Carries(Equipment inventory, uint item)
    {
        NetworkFormId wanted = new FormId(item);
        for (var i = 0; i < inventory.ItemsCount; i++)
        {
            if (inventory.GetItems(i).FormId == wanted)
                return true;
        }

        return false;
    }

    private NotebookVerdict? Check(NotebookVerdict verdict)
    {
        if (!IsLoaded)
            return NotebookVerdict.NotReady;
        return verdict == NotebookVerdict.Accepted ? null : verdict;
    }

    private void Show(NotebookRecord notebook)
    {
        customItems.Define(notebook.Key, CustomItem.CopyOf(new FormId(NotebookRules.BookBase)).WithName(notebook.Title).WithValue(0));
        bookTexts.Set(notebook.Key, NotebookRules.BuildBook(notebook.Title, notebook.Text, Settings, pictures.Blank));
    }

    private void GiveWhenMade(PlayerId player, NotebookRecord notebook, int attemptsLeft)
    {
        if (customItems.TryGet(notebook.Key, out var item))
        {
            if (!entities.TryLookup(player, out MainCharacter main))
            {
                logger.LogWarning("[CyrodiilRP] {Player} left before notebook #{Notebook} was handed over; staff can give it as custom:{Key}.",
                    player, notebook.Id, notebook.Key);
                return;
            }

            inventories.Add(EntityHandle.Of(main).As<Equipment>(), new InventoryEntry(item, 1, 0));
            callbacks.Raise(GivenEvent, Given, player, notebook);
            return;
        }

        if (attemptsLeft <= 1)
        {
            logger.LogError("[CyrodiilRP] Notebook #{Notebook} has no item after {Attempts} tries; {Player} did not get it.",
                notebook.Id, GiveAttempts, player);
            return;
        }

        timers.RunAfter(GiveJob, GiveRetry, () => GiveWhenMade(player, notebook, attemptsLeft - 1));
    }
}
