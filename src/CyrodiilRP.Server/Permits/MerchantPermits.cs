using System.Globalization;
using CyrodiilRP.Data;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Faction;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Common.Statuses;
using OblivionMP.SDK.Serverside.Books;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Permits;

// The trade permits, custom items a merchant carries: the Imperial office's freelance permit, which the Imperial
// Registrar sells and the office takes back from anyone whose Mercantile falls below the line, and a chartered merchant
// guild's, which its ranks hand to members and which only the guild takes back. What a seller carries sets their terms
// at the auction house. Runs on the update thread.
[Service]
internal sealed partial class MerchantPermits(
    ICustomItems customItems,
    IBookTexts bookTexts,
    PermitSeals seals,
    Localizer texts,
    IEntities entities,
    Inventories inventories,
    OnlinePlayers online,
    Factions factions,
    RpConfig config,
    Timers timers,
    RpChat chat,
    ILogger logger)
{
    public const string KeyPrefix = "cyrodiilrp.permit.";
    public const string FreelanceKey = KeyPrefix + "freelance";
    private const string GuildKeyPrefix = KeyPrefix + "guild.";

    // The Mages Guild's charter, a sealed sheet of paper, copied under each permit's name and worth nothing to a trader.
    private const uint PermitBase = 0x00026D8B;
    private const string FreelanceName = "Imperial Trade Permit";
    public const string GuildNameSuffix = " Trade Permit";

    private const string CheckJob = "permits.check";

    private readonly HashSet<long> _definedGuilds = [];

    private PermitSettings Settings => config.Permits;

    private void Start()
    {
        customItems.Define(FreelanceKey, CustomItem.CopyOf(new FormId(PermitBase)).WithName(FreelanceName).WithValue(0));
        bookTexts.Set(FreelanceKey, PermitBooks.Freelance(texts, config.Auction.Freelance, Settings.FreelanceMercantile, seals.Freelance));
        foreach (var faction in factions.All.Where(faction => faction.MerchantCity != MerchantCity.None))
            DefineGuild(faction);

        factions.Chartered += OnChartered;
        online.Playing += Check;
        timers.RunEvery(CheckJob, Settings.CheckEvery, CheckAll);
    }

    private void Stop()
    {
        factions.Chartered -= OnChartered;
        online.Playing -= Check;
    }

    // The best permit carried: a chartered guild's over the freelance one over none.
    public MerchantStanding Read(PlayerId player)
    {
        if (!entities.TryLookup(player, out MainCharacter main))
            return MerchantStanding.Free;

        var inventory = EntityHandle.Of(main).As<Equipment>();
        var best = MerchantStanding.Free;
        for (var i = 0; i < inventory.ItemsCount; i++)
        {
            if (!customItems.TryFind(inventory.GetItems(i).FormId, out var item))
                continue;

            if (FindGuild(item.Key) is { } guild)
                return new MerchantStanding(MerchantTier.Guild, guild.MerchantCity);
            if (item.Key == FreelanceKey)
                best = new MerchantStanding(MerchantTier.Freelance, MerchantCity.None);
        }

        return best;
    }

    // A permit stays off the auction house: it is a merchant's, not a ware.
    public bool IsPermit(NetworkFormId item) =>
        customItems.TryFind(item, out var found) && found.Key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    public bool TryReadMercantile(PlayerId player, out int mercantile)
    {
        mercantile = 0;
        if (!entities.TryLookup(player, out MainCharacter main) || !main.As<SkillAttributes>().TryGetEffective((CharacterAttribute)(byte)Stat.Mercantile, out var value))
            return false;

        mercantile = (int)MathF.Round(value);
        return true;
    }

    public bool CarriesFreelance(PlayerId player) =>
        customItems.TryGet(FreelanceKey, out var permit) && Count(player, permit) > 0;

    // Null when the player may buy it: their Mercantile is up to the line and they carry none yet. Gold is the caller's.
    public Phrase? CheckFreelance(PlayerId player)
    {
        if (!customItems.TryGet(FreelanceKey, out _))
            return PermitText.NotReady;
        if (!TryReadMercantile(player, out var mercantile) || mercantile < Settings.FreelanceMercantile)
            return PermitText.NeedMercantile(Settings.FreelanceMercantile, mercantile);
        return CarriesFreelance(player) ? PermitText.HaveOne : null;
    }

    // False when the character is not in the world or the item does not exist yet.
    public bool TryGiveFreelance(PlayerId player) =>
        customItems.TryGet(FreelanceKey, out var permit) && TryGive(player, permit);

    // Null when the guild's permit went to the member.
    public Phrase? IssueGuild(FactionRecord faction, FactionMemberRecord member)
    {
        var name = faction.Name;
        if (faction.MerchantCity == MerchantCity.None)
            return PermitText.NotChartered(name);
        if (factions.FindOnline(member) is not { } target || !target.IsPlaying)
            return PermitText.NotInWorld(member.Name);
        if (!customItems.TryGet(GuildKey(faction.Id), out var permit))
            return PermitText.NotReady;
        if (Count(target.Id, permit) > 0)
            return PermitText.HasOne(member.Name, name);
        if (!TryGive(target.Id, permit))
            return PermitText.NotInWorld(member.Name);

        chat.Notify(target, PermitText.Received(name));
        return null;
    }

    private void OnChartered(FactionRecord faction)
    {
        if (faction.MerchantCity != MerchantCity.None)
            DefineGuild(faction);
    }

    // Once a run: a guild renamed keeps its permit's old name until the next start, as a client copies an item once.
    private void DefineGuild(FactionRecord faction)
    {
        if (!_definedGuilds.Add(faction.Id))
            return;

        customItems.Define(GuildKey(faction.Id), CustomItem.CopyOf(new FormId(PermitBase)).WithName(faction.Name + GuildNameSuffix).WithValue(0));
        bookTexts.Set(GuildKey(faction.Id), PermitBooks.Guild(texts, faction, config.Auction.Guild, seals.Guild(faction.MerchantCity)));
    }

    // The faction a guild permit's key names, while it holds a charter: a charter taken back voids its permits.
    private FactionRecord? FindGuild(string key) =>
        key.StartsWith(GuildKeyPrefix, StringComparison.Ordinal)
        && long.TryParse(key.AsSpan(GuildKeyPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
        && factions.Find(id) is { MerchantCity: not MerchantCity.None } faction
            ? faction
            : null;

    private void CheckAll()
    {
        foreach (var player in online.All.Where(player => player.IsPlaying))
            Check(player);
    }

    // The Imperial office's check: a freelance permit in the hands of someone below the line is void.
    private void Check(OnlinePlayer player)
    {
        if (!customItems.TryGet(FreelanceKey, out var permit) || !TryReadMercantile(player.Id, out var mercantile)
            || mercantile >= Settings.FreelanceMercantile)
            return;

        var count = Count(player.Id, permit);
        if (count == 0 || !entities.TryLookup(player.Id, out MainCharacter main)
            || !inventories.TryTake(EntityHandle.Of(main).As<Equipment>(), StackOf(permit, count)))
            return;

        chat.Notify(player, PermitText.Revoked(Settings.FreelanceMercantile));
        logger.LogInformation("[CyrodiilRP] {Player}'s freelance trade permit is void: Mercantile {Mercantile}, below {Needed}.",
            player.Ref, mercantile, Settings.FreelanceMercantile);
    }

    private int Count(PlayerId player, NetworkFormId permit) =>
        entities.TryLookup(player, out MainCharacter main) ? inventories.CountCarried(EntityHandle.Of(main).As<Equipment>(), StackOf(permit, 1)) : 0;

    private bool TryGive(PlayerId player, NetworkFormId permit)
    {
        if (!entities.TryLookup(player, out MainCharacter main))
            return false;

        inventories.Add(EntityHandle.Of(main).As<Equipment>(), new InventoryEntry(permit, 1, 0));
        return true;
    }

    private static string GuildKey(long factionId) => GuildKeyPrefix + factionId.ToString(CultureInfo.InvariantCulture);

    // A permit has no wear and no charge.
    private static ItemStackData StackOf(NetworkFormId item, int count) =>
        new() { BaseId = item, Count = count, Durability = InventoryEntry.NoInstanceOverride, Charge = InventoryEntry.NoInstanceOverride };
}
