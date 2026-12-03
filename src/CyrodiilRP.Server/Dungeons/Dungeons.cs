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
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Archetypes;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Dungeons;

// Keeps each dungeon's run: started by the first character in, filled anew then, over when the last one is out.
[Service]
internal sealed partial class Dungeons(
    DungeonRunRegistry runs, ZoneResolver resolver, OnlinePlayers online, Parties parties, IEntities entities,
    SessionRespawn respawn, RpConfig config, SystemClock clock, Timers timers, RpChat chat, ILogger logger)
{
    private const string WatchJob = "dungeons.watch";
    private static readonly TimeSpan WatchEvery = TimeSpan.FromSeconds(1);

    // A character out of sight this long has left: a moment without a place is not a way out.
    private const long GoneAfterMs = 3_000;

    // A character that leaves this soon after dying left because of it.
    private const long DeathLingersMs = 10_000;

    private readonly HashSet<AreaId> _known = [];
    private readonly Dictionary<(AreaId Area, Guid Character), long> _unseenSince = [];
    private readonly Dictionary<Guid, long> _diedAt = [];

    private DungeonSettings Settings => config.Dungeons;

    private void Start() => timers.RunEvery(WatchJob, WatchEvery, Watch);

    private void Watch()
    {
        if (!Settings.Enabled)
            return;

        var now = clock.MonotonicMs;
        var seen = new Dictionary<AreaId, List<OnlinePlayer>>();
        HashSet<AreaId>? spawning = null;
        foreach (var player in online.All.Where(player => player.IsLive && player.IsPlaying))
        {
            if (!resolver.TryLocate(player.Id, out var cell) || !IsDungeon(cell, ref spawning))
                continue;
            // The dead are not in the run: it waits for them as for one who dropped.
            if (IsDead(player))
            {
                _diedAt[player.ReadyMId] = now;
                continue;
            }
            if (!seen.TryGetValue(cell.Area, out var there))
                seen.Add(cell.Area, there = []);
            there.Add(player);
        }

        foreach (var (area, there) in seen)
        {
            var run = runs.Find(area) ?? Begin(area, there[0]);
            foreach (var player in there)
            {
                _unseenSince.Remove((area, player.ReadyMId));
                if (run.Inside.Contains(player.ReadyMId))
                    continue;
                run.Enter(player.ReadyMId, ReadLevel(player));
                Announce(run, player);
            }
        }

        foreach (var run in runs.All.ToList())
            Follow(run, seen.GetValueOrDefault(run.Area) ?? [], now);
    }

    // An interior with a spawner in it that no level zone claims. Once known it stays one.
    private bool IsDungeon(ZoneCell cell, ref HashSet<AreaId>? spawning)
    {
        if (cell.Kind != ParentCellKind.Interior || !DungeonRules.IsInterior(cell.Area) || resolver.Find(cell) is not null
            || Settings.Excludes(ZoneCell.InteriorFormId(cell.Area)))
            return false;
        if (_known.Contains(cell.Area))
            return true;

        if (spawning is null)
        {
            spawning = [];
            foreach (var spawner in entities.Query<Spawner>())
                spawning.Add(spawner.Area);
        }
        return spawning.Contains(cell.Area) && _known.Add(cell.Area);
    }

    // The whole party of the one who starts the run counts, in or out: the run is as hard as the party is big and
    // as high as its highest character.
    private DungeonRun Begin(AreaId area, OnlinePlayer first)
    {
        var run = runs.Begin(area);
        foreach (var member in parties.MembersOf(first))
            run.Count(member.ReadyMId, ReadLevel(member));
        logger.LogInformation("[CyrodiilRP] dungeons.run started in {Area} by {Player} with a party of {Party}.", area, first.Id, run.Characters);
        return run;
    }

    private void Announce(DungeonRun run, OnlinePlayer player)
    {
        var health = DungeonRules.Health(run.Characters, Settings);
        var damage = DungeonRules.Damage(run.Characters, Settings);
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Player} is in. Level {Level}, {Characters} characters, health x{Health}, damage x{Damage}.",
            run.Area, player.Id, run.Level, run.Characters, health, damage);
        chat.Notify(player, DungeonsText.Entered(run.Level, Shown(health), Shown(damage)));
    }

    private void Follow(DungeonRun run, List<OnlinePlayer> there, long now)
    {
        foreach (var character in run.Inside.Where(inside => there.All(player => player.ReadyMId != inside)).ToList())
        {
            // One who came back to the server and has not taken the character over yet is still away.
            var dropped = !online.All.Any(player => player.IsLive && player.IsPlaying && player.ReadyMId == character);
            var died = _diedAt.TryGetValue(character, out var at) && now - at <= DeathLingersMs;
            var key = (run.Area, character);
            if (!dropped && !died)
            {
                _unseenSince.TryAdd(key, now);
                if (now - _unseenSince[key] < GoneAfterMs)
                    continue;
            }

            run.Leave(character, dropped || died, now, Settings.GraceSeconds);
            _unseenSince.Remove(key);
            _diedAt.Remove(character);
            logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Character} is out ({Why}).", run.Area, character,
                dropped ? "dropped, awaited" : died ? "died, awaited" : "walked out");
        }

        foreach (var late in run.Expire(now))
            logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: {Character} did not come back in time.", run.Area, late);

        if (!run.IsReset)
            Refill(run);

        if (!run.IsOver)
            return;
        runs.End(run.Area);
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area} is over.", run.Area);
    }

    // Every run starts on a dungeon filled anew, and at the run's level: what the save or the last run left goes. The run is
    // the main dimension's: this prototype makes no copies.
    private void Refill(DungeonRun run)
    {
        if (!entities.TryLookup<Cell, FullCellId>(new FullCellId(FullAreaId.InMain(run.Area), OblivionCellIds.Interior), out var cell)
            || !cell.As<CellSeeding>().IsSeeded)
            return;

        respawn.RespawnNow(cell);
        run.IsReset = true;
        logger.LogInformation("[CyrodiilRP] dungeons.run in {Area}: the dungeon is set to fill anew.", run.Area);
    }

    private bool IsDead(OnlinePlayer player) => entities.TryLookup(player.Id, out MainCharacter main) && main.HpBase > 0 && main.Hp <= 0;

    private int? ReadLevel(OnlinePlayer player) => player.IsLive && entities.TryLookup(player.Id, out MainCharacter main) ? main.Level : null;

    private static string Shown(double times) => times.ToString("0.##", CultureInfo.InvariantCulture);
}
