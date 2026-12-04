using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using CyrodiilRP.Server.Characters;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Economy;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Interactions;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using OblivionMP.SDK.Common.Books;
using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Notebooks;

// The notebooks' window, from /notebook or the G wheel: the notebooks the reader carries, one open to read and write in,
// and a new one for gold. What it shows goes to that window only, after each change.
[Service]
internal sealed partial class NotebookWindows(
    RpcHandlers rpc,
    CommandRegistry commands,
    SelfMenu self,
    OnlinePlayers online,
    Notebooks notebooks,
    Wallet wallet,
    RpChat chat,
    Audit audit)
{
    private const string Option = "self.notebook";
    private const int OptionOrder = 26;
    private const string CreateAction = "notebook.create";
    private const string WriteAction = "notebook.write";
    private const long NoneShown = 0;

    private readonly Dictionary<OnlinePlayer, OpenNotebookWindow> _open = [];

    private void Start()
    {
        commands.Add(new CommandSpec { Name = "notebook", Usage = NotebookText.CmdNotebook, Category = CommandCategory.Roleplay, NeedsCharacter = true },
            call => Toggle(call.Sender));
        self.Add(new SelfOption { Id = Option, Label = NotebookText.Option, Icon = WheelIcons.Book, Order = OptionOrder, Run = Open });
        rpc.NotebookOpened += OnOpened;
        rpc.NotebookCreated += OnCreated;
        rpc.NotebookWritten += OnWritten;
        rpc.NotebookLeft += OnLeft;
        notebooks.Given += OnGiven;
        online.Left += player => _open.Remove(player);
    }

    private void Toggle(OnlinePlayer player)
    {
        if (_open.ContainsKey(player))
            Close(player);
        else
            Open(player);
    }

    private void Open(OnlinePlayer player)
    {
        if (player.Character is not { } character)
            return;

        _open[player] = new OpenNotebookWindow(character.Id, NoneShown);
        SendState(player);
    }

    private void OnOpened(PlayerId id, long notebook)
    {
        if (!TryFindOpen(id, out var player, out var open))
            return;

        _open[player] = open with { Shown = notebook };
        SendState(player);
    }

    private void OnCreated(PlayerId id, string title)
    {
        if (!TryFindOpen(id, out var player, out var open))
            return;

        notebooks.Create(player.Id, open.CharacterId, title, (verdict, notebook) =>
        {
            if (notebook is not null)
                audit.Log(CreateAction, player.Ref, CharacterRecord.FormatRef(open.CharacterId),
                    new CreateDetails(notebook.Id, notebook.Title, notebooks.Settings.Price));

            Answer(player, verdict == NotebookVerdict.Accepted ? NotebookText.Created(notebook!.Title, notebooks.Settings.Price) : Explain(verdict),
                verdict == NotebookVerdict.Accepted, shown: notebook?.Id);
        });
    }

    private void OnWritten(PlayerId id, long notebook, string text)
    {
        if (!TryFindOpen(id, out var player, out var open))
            return;

        notebooks.Write(player.Id, open.CharacterId, notebook, text, (verdict, written) =>
        {
            if (written is not null)
                audit.Log(WriteAction, player.Ref, CharacterRecord.FormatRef(open.CharacterId),
                    new WriteDetails(written.Id, written.Title, written.Text.Length));

            Answer(player, verdict == NotebookVerdict.Accepted ? NotebookText.Written(written!.Title) : Explain(verdict),
                verdict == NotebookVerdict.Accepted, shown: written?.Id);
        });
    }

    private void OnGiven(PlayerId id, NotebookRecord notebook)
    {
        if (!TryFindOpen(id, out var player, out var open))
            return;

        _open[player] = open with { Shown = notebook.Id };
        SendState(player);
    }

    private void OnLeft(PlayerId id)
    {
        if (online.TryGet(id, out var player))
            _open.Remove(player);
    }

    private Phrase Explain(NotebookVerdict verdict) => verdict switch
    {
        NotebookVerdict.Accepted => throw new ArgumentOutOfRangeException(nameof(verdict), verdict, "An accepted change is answered with what it did."),
        NotebookVerdict.TitleEmpty => NotebookText.TitleEmpty,
        NotebookVerdict.TitleTooLong => NotebookText.TitleTooLong(notebooks.Settings.MaxTitleLength),
        NotebookVerdict.TextTooLong => NotebookText.TextTooLong(notebooks.Settings.MaxLength),
        NotebookVerdict.TooManyLines => NotebookText.TooManyLines(notebooks.Settings.MaxLines),
        NotebookVerdict.Markup => NotebookText.Markup,
        NotebookVerdict.ControlCharacter => NotebookText.ControlCharacter,
        NotebookVerdict.UnknownPicture => NotebookText.UnknownPicture,
        NotebookVerdict.PictureChanged => NotebookText.PictureChanged,
        NotebookVerdict.Poor => NotebookText.Poor(notebooks.Settings.Price),
        NotebookVerdict.NotCarried => NotebookText.NotCarried,
        NotebookVerdict.NotReady => NotebookText.NotReady,
    };

    private bool TryFindOpen(PlayerId id, [NotNullWhen(true)] out OnlinePlayer? player, [NotNullWhen(true)] out OpenNotebookWindow? open)
    {
        open = null;
        if (!online.TryGet(id, out player) || !_open.TryGetValue(player, out open))
            return false;

        if (player.Character?.Id == open.CharacterId)
            return true;

        // The character changed under the window: it closes rather than write for another one.
        Close(player);
        return false;
    }

    private void Close(OnlinePlayer player)
    {
        _open.Remove(player);
        if (player.IsLive)
            rpc.SendNotebookClosed(player.Id);
    }

    // Onto the window, or into the corner when it closed meanwhile. The window then shows the notebook the change was on.
    private void Answer(OnlinePlayer player, Phrase text, bool done, long? shown)
    {
        if (!player.IsLive)
            return;

        if (!_open.TryGetValue(player, out var open))
        {
            chat.Notify(player, text);
            return;
        }

        if (shown is { } id)
            _open[player] = open with { Shown = id };

        rpc.SendNotebookAnswer(player.Id, chat.Translate(player, text), done);
        SendState(player);
    }

    private void SendState(OnlinePlayer player)
    {
        var open = _open[player];
        var carried = notebooks.ListCarried(player.Id);
        var shown = carried.FirstOrDefault(notebook => notebook.Id == open.Shown);
        var gold = wallet.TryCount(player.Id, out var counted) ? counted : 0;
        var settings = notebooks.Settings;
        var view = new NotebookWindowView(
            carried.Select(notebook => new NotebookItemView(notebook.Id, notebook.Title)).ToList(),
            shown is null ? null : new NotebookPageView(shown.Id, shown.Title, shown.Text),
            settings.Price, gold, settings.MaxTitleLength, settings.MaxLength, settings.MaxLines, settings.Ornaments, BookLine.Initials, NotebookRules.ListPictures(settings));
        rpc.SendNotebookState(player.Id, JsonSerializer.Serialize(view, NotebookJson.Letters.NotebookWindowView));
    }

    private sealed record CreateDetails(long Notebook, string Title, int Price);

    private sealed record WriteDetails(long Notebook, string Title, int Length);
}
