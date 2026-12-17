using System.Collections.Immutable;
using System.Numerics;
using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Goodies;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using CyrodiilRP.Server.Zones;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Dungeons;

// The reward chest of a dungeon run: none while the run's creatures live, then a chest the server makes where the last
// one fell, holding one token. A chest is the game's own object that stands still, so no game's physics moves it, and
// characters walk through it, so one in a narrow corridor blocks nobody. Once
// the corpse lies still, the spot is the corpse, or where the creature last stood alive when the corpse lies far from
// there or below it (a crack, a chasm, lava), and one player's game finds the floor under it, under where it stood
// when the corpse has none. Opening the chest is always refused, and each
// character the run counts gets a share of their own as they open it, once: rolled from the tier's table into their
// pack. Nobody can take another's share, so the run may stand round the chest. A container's contents are one list for
// everyone, so no player is shown a chest of their own; the token only keeps it from looking empty while the menu waits
// for the refusal, and taking it is refused too.
[Service]
internal sealed partial class DelveChests(
    DungeonRunRegistry runs,
    DelveChestRegistry chests,
    IEntities entities,
    ServerRefIds refIds,
    ICustomItems customItems,
    Inventories inventories,
    LootRewards rewards,
    OnlinePlayers online,
    Proximity proximity,
    RpChat chat,
    RpcHandlers rpc,
    RpConfig config,
    SystemClock clock,
    ZoneResolver resolver,
    Timers timers,
    ILogger logger)
{
    public const string TokenKey = "cyrodiilrp.delve_spoils";

    // The chest the server makes: the game's empty upper class chest (ChestClutterUpper02Empty), which holds nothing of
    // its own, and its asset for the game that finds where it rests.
    public const uint ChestBase = 0x000086C5;
    private const string ChestAsset = "/Game/Forms/worldobjects/container/ChestClutterUpper02Empty.ChestClutterUpper02Empty";

    // An object's actor faces its heading itself, a quarter turn off an entity's Rotation (BuildingReferences).
    private const float ObjectYawOffset = -90f;

    private const string WatchJob = "delve.watch";
    private const string RestJob = "rpc.delve_rest_found";
    private static readonly TimeSpan WatchEvery = TimeSpan.FromSeconds(1);

    // The run's refill marks the interior for the game's own refill, which the SDK rolls on its next update. The run is
    // followed after that, so the creatures counted are the new ones.
    private const long SetUpAfterMs = 2_000;

    // How long the game asked waits to say where the chest rests, before the next try.
    private const long RestWaitMs = 3_000;

    // How long a corpse may roll or fall before the spot is taken where it lies.
    private const long SettleMostMs = 5_000;

    private DelveSettings Settings => config.Delve;

    // The zone each character (ReadyM id) last stood in outside, which a run they walk into belongs to.
    private readonly Dictionary<Guid, string> _lastZone = [];

    private void Start()
    {
        customItems.Define(TokenKey, CustomItem.CopyOf(GoodieBoxes.Basket)
            .WithIconOf(GoodieBoxes.CandlesBox)
            .WithMesh(GoodieBoxes.ChestMesh)
            .WithName(Settings.TokenName)
            .WithValue(0)
            .WithWeight(0f));
        rpc.DelveRestFound += OnRestFound;
        timers.RunEvery(WatchJob, WatchEvery, Watch);
    }

    private void Stop() => rpc.DelveRestFound -= OnRestFound;

    private void Watch()
    {
        if (!Settings.Enabled)
            return;

        var now = clock.MonotonicMs;
        NoteZones();
        foreach (var run in runs.All)
        {
            if (run.IsUnderWay && chests.Find(run.EntranceArea) is null)
                chests.Begin(run.EntranceArea, now, ZoneOf(run));
        }

        foreach (var chest in chests.All.ToList())
        {
            if (runs.Find(chest.Area.Dimension) is not { } run)
            {
                foreach (var player in online.All.Where(player => player.IsLive && chest.Marked.Contains(player.ReadyMId)))
                    SendMark(player, chest, DelveMark.Gone);
                TakeAway(chest);
                chests.End(chest.Area);
                continue;
            }

            switch (chest.State)
            {
                case DelveChestState.Waiting when now - chest.SinceMs >= SetUpAfterMs:
                    SetUp(chest, now);
                    break;
                case DelveChestState.Fighting:
                    Follow(chest, run, now);
                    break;
                case DelveChestState.Settling:
                    Settle(chest, run, now);
                    break;
                case DelveChestState.Placing when now - chest.SinceMs >= RestWaitMs:
                    logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: no game said where the chest rests under {Spot}.", chest.Area.Area.ToManaged(), chest.Spot);
                    TryNext(chest, run, now);
                    break;
                case DelveChestState.Placing:
                    Mark(chest, run, false);
                    break;
                case DelveChestState.Open:
                    Sweep(chest);
                    Mark(chest, run, false);
                    break;
                case DelveChestState.Waiting:
                case DelveChestState.None:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(chest), chest.State, "Unknown delve chest state");
            }
        }
    }

    private void SetUp(DelveChest chest, long now)
    {
        if (!TryFindInterior(chest.Area, out var cell) || !customItems.TryGet(TokenKey, out _))
        {
            logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: the interior or the token is not there, so the run has no chest.", chest.Area);
            chests.Put(chest with { State = DelveChestState.None });
            return;
        }

        // A chest of an earlier run that ended while its interior was not loaded is still in the interior's save.
        var leftover = new List<Container>();
        foreach (var container in entities.Query<Container>().InScope(cell))
        {
            if (IsOurs(container) && chests.FindByChest(container.RefId) is null)
                leftover.Add(container.Keep());
        }

        foreach (var container in leftover)
        {
            logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: the chest {Chest:X8} of an earlier run is taken away.", chest.Area, container.RefId);
            entities.Delete(container);
        }

        var tier = DelveTierRules.Pick(Settings.OddsFor(chest.Zone), Random.Shared.NextDouble());
        chests.Put(chest with { State = DelveChestState.Fighting, Tier = tier, SinceMs = now });
        logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: {Tier} for the zone {Zone}, dropped by the run's last creature.",
            chest.Area, tier, chest.Zone ?? DelveSettings.DefaultZone);
    }

    private void Follow(DelveChest chest, DungeonRun run, long now)
    {
        if (!TryFindInterior(chest.Area, out var cell))
            return;

        var alive = new Dictionary<uint, Vector3>();
        var corpses = new Dictionary<uint, Vector3>();
        foreach (var npc in entities.Query<Npc>().InScope(cell))
        {
            if (npc.SpawnerRefId == 0)
                continue;

            if (EntityHandle.Of(npc).TryAs<Vitals>(out var vitals) && vitals.IsDead)
                corpses[npc.RefId] = npc.Position;
            else
                alive[npc.RefId] = npc.Position;
        }

        var saw = chest.SawCreatures || alive.Count > 0;
        if (!DelveChestRules.IsCleared(saw, alive.Count, now - chest.SinceMs, Settings.OpenAfterMs))
        {
            var counted = corpses.Count != chest.Slain || alive.Count + corpses.Count != chest.Creatures;
            chests.Put(chest with
            {
                SawCreatures = saw, Slain = corpses.Count, Creatures = alive.Count + corpses.Count, Alive = alive.ToImmutableDictionary(),
            });
            Mark(chests.Find(chest.Area)!, run, counted);
            return;
        }

        var aliveBefore = chest.Alive;
        chest = chest with
        {
            SawCreatures = saw, Slain = corpses.Count, Creatures = corpses.Count, Alive = [], Yaw = (float)(Random.Shared.NextDouble() * 360.0),
        };
        var characters = CharactersIn(run);
        if (DelveChestRules.LastKill(aliveBefore, alive.Keys.ToHashSet(), characters.Select(character => character.Position).ToList()) is { } kill)
        {
            var corpse = corpses.TryGetValue(kill.RefId, out var lies) ? lies : kill.Stood;
            chests.Put(chest with { State = DelveChestState.Settling, Kill = kill.RefId, Stood = kill.Stood, Spot = corpse, SinceMs = now });
            logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: cleared, {Npc:X8} was the last kill, at {Stood}.", chest.Area, kill.RefId, kill.Stood);
            return;
        }

        if (characters.Count == 0)
        {
            logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: cleared with no last kill and nobody inside, so the run has no chest.", chest.Area);
            chests.Put(chest with { State = DelveChestState.None });
            return;
        }

        var at = characters[0].Position;
        Ask(chest with { Stood = at }, run, at, DelveRestTry.Stood, now);
    }

    // Each second the last kill's corpse is looked at: once it lies still, or after the most a fall takes, its spot is
    // taken. A corpse gone has the chest where the creature stood.
    private void Settle(DelveChest chest, DungeonRun run, long now)
    {
        Mark(chest, run, false);
        if (!TryFindCorpse(chest, out var corpse))
        {
            Ask(chest, run, chest.Stood, DelveRestTry.Stood, now);
            return;
        }

        if (DelveChestRules.IsStill(chest.Spot, corpse) || now - chest.SinceMs >= SettleMostMs)
        {
            var spot = DelveChestRules.SpotOf(chest.Stood, corpse);
            Ask(chest, run, spot, spot == chest.Stood ? DelveRestTry.Stood : DelveRestTry.Spot, now);
            return;
        }

        chests.Put(chest with { Spot = corpse });
    }

    private bool TryFindCorpse(DelveChest chest, out Vector3 corpse)
    {
        corpse = default;
        if (!TryFindInterior(chest.Area, out var cell))
            return false;

        foreach (var npc in entities.Query<Npc>().InScope(cell))
        {
            if (npc.RefId != chest.Kill)
                continue;

            corpse = npc.Position;
            return true;
        }

        return false;
    }

    // The character of the run nearest the spot is asked where the chest rests under it. With nobody to ask, it stands at
    // the feet of where the creature stood.
    private void Ask(DelveChest chest, DungeonRun run, Vector3 spot, DelveRestTry attempt, long now)
    {
        var characters = CharactersIn(run);
        if (characters.Count == 0)
        {
            Place(chest, run, DelveChestRules.FallbackRest(chest.Stood));
            return;
        }

        var asked = characters.MinBy(character => Vector3.DistanceSquared(character.Position, spot)).Player;
        chests.Put(chest with { State = DelveChestState.Placing, Spot = spot, Try = attempt, Asked = asked.Id, SinceMs = now });
        rpc.SendDelveFindRest(asked.Id, ChestAsset, spot.X, spot.Y, spot.Z + DelveChestRules.RestLift, DelveChestRules.RestDrop, chest.Yaw,
            chest.Yaw + ObjectYawOffset, DelveChestRules.MostTilt, DelveChestRules.LookAround);
        logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: the chest drops at {Spot} ({Try}).", chest.Area, spot, attempt);
    }

    // The spot found no rest: where the creature stood is tried next, and with no rest there either the chest stands where
    // it stood.
    private void TryNext(DelveChest chest, DungeonRun run, long now)
    {
        switch (chest.Try)
        {
            case DelveRestTry.Spot:
                Ask(chest, run, chest.Stood, DelveRestTry.Stood, now);
                break;
            case DelveRestTry.Stood:
                logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: no rest under where the creature stood either, so the chest stands where it stood.",
                    chest.Area.Area.ToManaged());
                Place(chest, run, DelveChestRules.FallbackRest(chest.Stood));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(chest), chest.Try, "Unknown delve rest try");
        }
    }

    // What the game asked found: where the chest's box comes to lie on the ground under the spot, tilted to it.
    private void OnRestFound(PlayerId sender, DelveChestRest rest, bool rests)
    {
        var chest = chests.All.FirstOrDefault(chest => chest.State == DelveChestState.Placing && chest.Asked == sender);
        if (chest is null || runs.Find(chest.Area.Dimension) is not { } run)
            return;

        if (rests && DelveChestRules.IsRestOf(chest.Spot, rest))
        {
            Place(chest, run, rest);
            return;
        }

        logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: the game found no rest under {Spot} ({Rest}, {Rests}).", chest.Area, chest.Spot, rest, rests);
        TryNext(chest, run, clock.MonotonicMs);
    }

    private void Place(DelveChest chest, DungeonRun run, DelveChestRest rest)
    {
        if (!TryFindInterior(chest.Area, out var cell) || cell.MasterClient == PlayerId.Invalid || !customItems.TryGet(TokenKey, out var token))
        {
            logger.LogWarning("[CyrodiilRP] delve.chest in {Area}: the interior is not loaded, so the chest cannot be made.", chest.Area);
            chests.Put(chest with { State = DelveChestState.None });
            return;
        }

        var container = entities.Create<Container>(cell, cell.MasterClient);
        container.RefId = refIds.Next();
        container.BaseId = new FormId(ChestBase);
        container.Position = rest.Position;
        container.Rotation = chest.Yaw + ObjectYawOffset;
        container.Pitch = rest.Pitch;
        container.Roll = rest.Roll;
        container.IsPassable = true;
        inventories.Add(container.As<ContainerItems>(), new InventoryEntry(token, 1, 0));

        chest = chest with { State = DelveChestState.Open, ChestRefId = container.RefId, Position = rest.Position, Asked = PlayerId.Invalid, Marked = [] };
        chests.Put(chest);
        var inside = online.All.Where(player => player.IsLive && run.Inside.Contains(player.ReadyMId)).ToList();
        foreach (var player in inside)
            chat.Notify(player, DelveText.Unlocked);
        rewards.ShowAt(inside.Select(player => player.Id), rest.Position, ShowOf(chest.Tier));
        Mark(chest, run, false);
        logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: {Chest:X8} stands at {Position}, pitch {Pitch:0.#}, roll {Roll:0.#}.",
            chest.Area, container.RefId, rest.Position, rest.Pitch, rest.Roll);
    }

    // The progress for each character inside who has not taken their share and whose game does not show it as it
    // stands (new in the run, back from a load, which takes every effect, or since the chest stood), with the chest's
    // mark once it stands. One who left the run has both taken off. counted: the creatures slain changed, so everyone
    // shown is told.
    private void Mark(DelveChest chest, DungeonRun run, bool counted)
    {
        var marked = chest.Marked;
        foreach (var player in online.All.Where(player => player.IsLive))
        {
            var wanted = run.Inside.Contains(player.ReadyMId) && !chest.Claimed.Contains(player.ReadyMId);
            if (wanted && !marked.Contains(player.ReadyMId))
            {
                if (chest.State == DelveChestState.Open)
                    SendMark(player, chest, DelveMark.Open);
                SendProgress(player, chest);
                marked = marked.Add(player.ReadyMId);
            }
            else if (wanted && counted)
            {
                SendProgress(player, chest);
            }
            else if (!wanted && marked.Contains(player.ReadyMId))
            {
                SendMark(player, chest, DelveMark.Gone);
                marked = marked.Remove(player.ReadyMId);
            }
        }

        if (!marked.SetEquals(chest.Marked))
            chests.Put(chest with { Marked = marked });
    }

    private void SendMark(OnlinePlayer player, DelveChest chest, DelveMark mark) =>
        rpc.SendDelveMark(player.Id, chest.Position.X, chest.Position.Y, chest.Position.Z, mark.ToString(), chest.Tier.ToString(),
            ChestBase, chat.Translate(player, NameOf(chest.Tier)));

    private void SendProgress(OnlinePlayer player, DelveChest chest) =>
        rpc.SendDelveProgress(player.Id, DelveChestRules.BannerOf(chest.State, chest.Creatures).ToString(), chest.Slain, chest.Creatures,
            chest.Tier.ToString());

    private static Phrase NameOf(DelveTier tier) => tier switch
    {
        DelveTier.Standard => DelveText.ChestName,
        DelveTier.Epic => DelveText.ChestNameEpic,
        DelveTier.Legendary => DelveText.ChestNameLegendary,
    };

    // The burst on the chest as it stands, by its tier.
    private static GoodieRarity ShowOf(DelveTier tier) => tier switch
    {
        DelveTier.Standard => GoodieRarity.Uncommon,
        DelveTier.Epic => GoodieRarity.Rare,
        DelveTier.Legendary => GoodieRarity.Legendary,
    };

    // The token is never taken, from the chest or from anywhere a stray one lies.
    [EventHandler(Stage.Validate)]
    public void RefuseToken(in ItemTransferEvent transfer, EventContext context)
    {
        if (transfer.To.Kind == ItemHolderKind.Player && customItems.TryGet(TokenKey, out var token) && transfer.Stack.BaseId == token)
            context.Cancel();
    }

    // A delve chest is never browsed: opening it is refused, and hands whoever opens it their share.
    [EventHandler(Stage.Validate)]
    public void ClaimShare(in ContainerOpenEvent open, EventContext context)
    {
        if (chests.FindByChest(open.RefId) is not { } chest)
            return;

        context.Cancel(ContainerOpenReject.Refused);
        if (!online.TryGet(context.Origin, out var player) || !player.IsPlaying || !entities.TryLookup(context.Origin, out MainCharacter main))
            return;

        if (chest.State != DelveChestState.Open || runs.Find(chest.Area.Dimension) is not { } run)
        {
            chat.Notify(player, DelveText.NotYours);
            return;
        }

        if (!run.Holds(player.ReadyMId))
        {
            chat.Notify(player, DelveText.NotCounted);
            return;
        }

        if (chest.Claimed.Contains(player.ReadyMId))
        {
            chat.Notify(player, DelveText.Taken);
            return;
        }

        chests.Put(chest with { Claimed = chest.Claimed.Add(player.ReadyMId), Marked = chest.Marked.Remove(player.ReadyMId) });
        SendMark(player, chest, DelveMark.Gone);
        var table = Settings.Tables[DelveTierRules.OddsOf(Settings.OddsFor(chest.Zone), chest.Tier).Table];
        var won = Enumerable.Range(0, DelveTierRules.PrizesOf(Settings.PrizesEach, chest.Tier))
            .Select(_ => GoodieRules.Roll(table, Random.Shared.NextDouble, LootLists.Shipped))
            .ToList();
        rewards.Give(player, main, won, LootSource.DelveChest);
    }

    // The game's own people take from containers too, and what an NPC carries reaches the server only as the whole
    // list its game reports, so a token one took is taken back from it each second while the chest stands.
    private void Sweep(DelveChest chest)
    {
        if (!TryFindInterior(chest.Area, out var cell) || !customItems.TryGet(TokenKey, out var token))
            return;

        foreach (var npc in entities.Query<Npc>().InScope(cell))
        {
            var carried = EntityHandle.Of(npc).As<Equipment>();
            var taken = 0;
            for (var i = carried.ItemsCount - 1; i >= 0; i--)
            {
                if (carried.GetItems(i).FormId != token)
                    continue;

                carried.RemoveAtItems(i);
                taken++;
            }

            if (taken > 0)
                logger.LogInformation("[CyrodiilRP] delve.chest in {Area}: {Npc:X8} carried the spoils token, taken back.", chest.Area.Area.ToManaged(), npc.RefId);
        }
    }

    // The chest goes with its run. One whose interior is not loaded stays in the interior's save until the next run
    // there sets up.
    private void TakeAway(DelveChest chest)
    {
        if (chest.ChestRefId == 0 || !TryFindInterior(chest.Area, out var cell))
            return;

        Container? made = null;
        foreach (var container in entities.Query<Container>().InScope(cell))
        {
            if (container.RefId == chest.ChestRefId)
                made = container.Keep();
        }

        if (made is { } found)
            entities.Delete(found);
    }

    private static bool IsOurs(Container container) =>
        ServerRefIds.IsServerMade(container.RefId) && container.BaseId.FormId.Value == ChestBase;

    private List<(OnlinePlayer Player, Vector3 Position)> CharactersIn(DungeonRun run)
    {
        var characters = new List<(OnlinePlayer, Vector3)>();
        foreach (var player in online.All.Where(player => player.IsLive && player.IsPlaying && run.Inside.Contains(player.ReadyMId)))
        {
            if (proximity.TryLocate(player.Id, out var area, out var position) && area == run.Entrance
                && resolver.TryLocate(player.Id, out var cell) && cell.Dimension == run.Root)
                characters.Add((player, position));
        }

        return characters;
    }

    private void NoteZones()
    {
        foreach (var player in online.All.Where(player => player.IsLive && player.IsPlaying))
        {
            if (resolver.TryLocate(player.Id, out var cell) && cell.Kind == ParentCellKind.Exterior && resolver.Find(cell) is { } zone)
                _lastZone[player.ReadyMId] = zone.Id;
        }
    }

    private string? ZoneOf(DungeonRun run) =>
        resolver.Find(ZoneCell.From(new FullCellId(run.EntranceArea, OblivionCellIds.Interior)))?.Id
        ?? DelveTierRules.ZoneOf(run.Inside.Select(character => _lastZone.GetValueOrDefault(character)));

    private bool TryFindInterior(FullAreaId area, out Cell cell) =>
        entities.TryLookup(new FullCellId(area, OblivionCellIds.Interior), out cell);
}
