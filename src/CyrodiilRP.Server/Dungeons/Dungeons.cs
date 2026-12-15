using System.Globalization;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Party;
using CyrodiilRP.Server.Players;
using CyrodiilRP.Server.Zones;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Serverside.Archetypes;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Dimensions;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Dungeons;

// Keeps each dungeon run in a copy of its own: a party's, or the one everyone without a party shares. The door into a
// known dungeon leads into the copy, a door from inside a run to another interior into that run's copy of it. A dungeon
// entered in the main world (its first entry, a reconnect) is learned there and left as it is: reloading the player into
// a copy would put them at their spawn point, as every world load does.
[Service]
internal sealed partial class Dungeons(
    DungeonRunRegistry runs, KnownDungeons known, ZoneResolver resolver, OnlinePlayers online, Parties parties, IEntities entities,
    IDimensions dimensions, RpConfig config, SystemClock clock, Timers timers, RpChat chat, ILogger logger)
{
    private const string WatchJob = "dungeons.watch";
    private static readonly TimeSpan WatchEvery = TimeSpan.FromSeconds(1);

    // A character out of sight this long has left: a moment without a place is not a way out.
    private const long GoneAfterMs = 3_000;

    // A character that leaves this soon after dying left because of it.
    private const long DeathLingersMs = 10_000;

    // A character on the way into a run has this long to load before the run stops waiting for them.
    private const long LoadingLastsMs = 60_000;

    private const string CopyNamePrefix = "cyrodiilrp-dungeon-";

    private readonly Dictionary<RunCharacter, long> _unseenSince = [];
    private readonly Dictionary<Guid, long> _diedAt = [];
    private readonly List<DimensionId> _closing = [];

    private DungeonSettings Settings => config.Dungeons;

    private void Start() => timers.RunEvery(WatchJob, WatchEvery, Watch);

    // Runs on the server before the player's game takes the door, so the area behind it is joined from the copy.
    [EventHandler(Stage.Apply)]
    public void OnLoadDoor(in LoadDoorRequestedEvent ev, EventContext ctx)
    {
        var area = ev.Area;
        if (!Settings.Enabled || !DungeonRules.IsInterior(area))
            return;
        if (!online.TryGet(ev.Actor.PlayerId, out var player))
        {
            logger.LogWarning("[CyrodiilRP] dungeons.door into {Area}: {Player} is not online here, the door leads where it would.", area, ev.Actor.PlayerId);
            return;
        }

        var from = ctx.Dimension;
        if (runs.Find(from) is null && !(known.Contains(area) && IsDungeonArea(area)))
        {
            logger.LogInformation("[CyrodiilRP] dungeons.door: {Player} into {Area} from {Dimension}, no dungeon known there (known {Known}).",
                player.Id, area, from, known.Contains(area));
            return;
        }

        var copy = CopyFor(player, area, from);
        // A level above is where the door leads anyway: setting it while the player stands below reloads their world,
        // which puts them at their spawn point
        if (dimensions.ResolveArea(from, area).Dimension == copy)
        {
            logger.LogInformation("[CyrodiilRP] dungeons.run: {Player} goes back up into {Area} in {Dimension}.", player.Id, area, copy);
            return;
        }

        dimensions.SetPlayerDimension(player.Id, copy);
        logger.LogInformation("[CyrodiilRP] dungeons.run: {Player} goes through the door into {Area} in {Dimension}.", player.Id, area, copy);
    }

    private void Watch()
    {
        Close();
        if (!Settings.Enabled)
            return;

        var now = clock.MonotonicMs;
        var seen = new Dictionary<DungeonRun, List<SeenCharacter>>();
        HashSet<AreaId>? spawning = null;
        foreach (var player in online.All.Where(player => player.IsLive && player.IsPlaying))
        {
            if (!resolver.TryLocate(player.Id, out var cell) || cell.Kind != ParentCellKind.Interior)
                continue;

            if (runs.Find(cell.Dimension) is not { } run)
            {
                // A dungeon first entered in the main world is learned there, for the next entry through its door
                if (cell.Dimension == DimensionId.Main)
                    _ = IsDungeon(cell.Area, ref spawning);
                continue;
            }

            // The dead are not in the run: it waits for them as for one who dropped.
            if (IsDead(player))
            {
                _diedAt[player.ReadyMId] = now;
                continue;
            }
            if (!seen.TryGetValue(run, out var there))
                seen.Add(run, there = []);
            there.Add(new SeenCharacter(player, cell.Dimension));
        }

        foreach (var (run, there) in seen)
        {
            foreach (var (player, at) in there)
            {
                _unseenSince.Remove(new RunCharacter(run.Root, player.ReadyMId));
                var wasInside = run.Inside.Contains(player.ReadyMId);
                run.Enter(player.ReadyMId, ReadLevel(player), at);
                if (!wasInside)
                    Announce(run, player);
            }
        }

        foreach (var run in runs.All.ToList())
            Follow(run, seen.GetValueOrDefault(run) ?? [], now);
    }

    // An interior with a spawner in it that no level zone claims. Once seen to be one it is kept as one.
    private bool IsDungeon(AreaId area, ref HashSet<AreaId>? spawning)
    {
        if (!IsDungeonArea(area))
            return false;
        if (known.Contains(area))
            return true;

        if (spawning is null)
        {
            spawning = [];
            foreach (var spawner in entities.Query<Spawner>())
                spawning.Add(spawner.Area);
        }
        if (!spawning.Contains(area))
            return false;

        known.Learn(area);
        return true;
    }

    private bool IsDungeonArea(AreaId area) =>
        DungeonRules.IsInterior(area) && !Settings.Excludes(ZoneCell.InteriorFormId(area))
        && resolver.Find(new ZoneCell(area, ParentCellKind.Interior, 0, 0, DimensionId.Main)) is null;

    // The dimension the player joins the area from: a deeper level of the run they come from, else the copy of their
    // party, else the copy shared by everyone without a party, else a new one.
    private DimensionId CopyFor(OnlinePlayer player, AreaId area, DimensionId from)
    {
        var now = clock.MonotonicMs;
        if (runs.Find(from) is { } current)
        {
            // Loading into the other level, the character is nowhere the run can see
            var level = current.DimensionOf(area) ?? AddLevel(current, area, from);
            current.Await(player.ReadyMId, now + LoadingLastsMs, level);
            return level;
        }

        var party = parties.MembersOf(player).ToList();
        var alone = party.Count == 1;
        var run = runs.FindEntry(area, party.Select(member => member.ReadyMId).ToList(), alone) ?? Begin(area, party, alone);
        var copy = run.DimensionOf(area) ?? throw new InvalidOperationException($"The run of {run.EntranceArea} has no level for {area}.");
        run.Await(player.ReadyMId, now + LoadingLastsMs, copy);
        return copy;
    }

    // The whole party of the one who starts a party's run counts, in or out: the run is as hard as the party is big and
    // as high as its highest character.
    private DungeonRun Begin(AreaId area, List<OnlinePlayer> party, bool alone)
    {
        var copy = dimensions.Create(CopyOptions(DimensionId.Main, area));
        var run = runs.Begin(alone ? DungeonRunKind.Shared : DungeonRunKind.Party, area, copy);
        if (!alone)
        {
            foreach (var member in party)
                run.Count(member.ReadyMId, ReadLevel(member));
        }
        logger.LogInformation("[CyrodiilRP] dungeons.run started in {Area} as {Dimension}, {Kind}, {Characters} characters.",
            area, copy, run.Kind, run.Characters);
        return run;
    }

    private DimensionId AddLevel(DungeonRun run, AreaId area, DimensionId from)
    {
        var copy = dimensions.Create(CopyOptions(from, area));
        run.AddLevel(area, copy);
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: a level deeper, {Level} as {Dimension}.", run.EntranceArea, area, copy);
        return copy;
    }

    // Persistent, so a level nobody stands in is saved and comes back as it was left: a temporary dimension keeps nothing of
    // a cell the relay unloads. Its name is new for every copy, so nothing saved before is loaded into it, and its save
    // stays behind after the run.
    private static DimensionOptions CopyOptions(DimensionId parent, AreaId area) => new()
    {
        Name = $"{CopyNamePrefix}{area.ToManaged()}-{Guid.NewGuid():N}",
        Persistent = true,
        Parent = parent,
        Areas = new HashSet<AreaId> { area },
        Seed = true,
    };

    private void Announce(DungeonRun run, OnlinePlayer player)
    {
        var health = DungeonRules.Health(run.Characters, Settings);
        var damage = DungeonRules.Damage(run.Characters, Settings);
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Player} is in. Level {Level}, {Characters} characters, health x{Health}, damage x{Damage}.",
            run.EntranceArea, player.Id, run.Level, run.Characters, health, damage);
        chat.Notify(player, DungeonsText.Entered(run.Level, Shown(health), Shown(damage)));
    }

    private void Follow(DungeonRun run, List<SeenCharacter> there, long now)
    {
        foreach (var character in run.Inside.Where(inside => !run.IsAwaited(inside) && there.All(seen => seen.Player.ReadyMId != inside)).ToList())
        {
            // One who came back to the server and has not taken the character over yet is still away.
            var dropped = !online.All.Any(player => player.IsLive && player.IsPlaying && player.ReadyMId == character);
            var died = _diedAt.TryGetValue(character, out var at) && now - at <= DeathLingersMs;
            var key = new RunCharacter(run.Root, character);
            if (!dropped && !died)
            {
                _unseenSince.TryAdd(key, now);
                if (now - _unseenSince[key] < GoneAfterMs)
                    continue;
            }

            run.Leave(character, dropped || died, now, Settings.GraceSeconds);
            _unseenSince.Remove(key);
            _diedAt.Remove(character);
            logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Character} is out ({Why}).", run.EntranceArea, character,
                dropped ? "dropped, awaited" : died ? "died, awaited" : "walked out");
        }

        foreach (var late in run.Expire(now))
            logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Character} did not come back in time.", run.EntranceArea, late);

        if (!run.IsOver)
            return;
        runs.End(run);
        _closing.AddRange(run.Dimensions);
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area} is over, its copy goes.", run.EntranceArea);
    }

    // Deepest first: a dimension is not deleted while one under it is still going.
    private void Close()
    {
        while (_closing.Count > 0)
        {
            var copy = _closing[0];
            try
            {
                if (dimensions.Exists(copy))
                    dimensions.Delete(copy);
            }
            catch (InvalidOperationException exception)
            {
                logger.LogDebug("[CyrodiilRP] dungeons.run: {Dimension} waits for the levels under it ({Reason}).", copy, exception.Message);
                return;
            }
            _closing.RemoveAt(0);
        }
    }

    private bool IsDead(OnlinePlayer player) => entities.TryLookup(player.Id, out MainCharacter main) && main.HpBase > 0 && main.Hp <= 0;

    private int? ReadLevel(OnlinePlayer player) => player.IsLive && entities.TryLookup(player.Id, out MainCharacter main) ? main.Level : null;

    private static string Shown(double times) => times.ToString("0.##", CultureInfo.InvariantCulture);

    // A character seen in a run, and the level they stand in.
    private sealed record SeenCharacter(OnlinePlayer Player, DimensionId At);
}
