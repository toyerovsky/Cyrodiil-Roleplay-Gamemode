using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Archetypes;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Zones;

[Service]
internal sealed partial class ZoneSpawns(IEntities entities, ZoneResolver resolver, SessionScaling scaling, Watchdog watchdog, RpConfig config, ILogger logger)
{
    private readonly Dictionary<SpawnOrigin, uint> _originals = [];
    private readonly HashSet<SpawnOrigin> _unspawned = [];
    private readonly HashSet<SpawnOrigin> _closed = [];
    private readonly Dictionary<SpawnOrigin, int> _refills = [];

    private ZoneSettings Settings => config.Zones;

    public const int BeforeRespawn = 99;
    public const int AfterRespawn = 101;

    [UpdateOrder(BeforeRespawn)]
    private void Update() => watchdog.Run("zones.offsets", SetOffsets);

    private void SetOffsets()
    {
        _unspawned.Clear();
        _closed.Clear();
        var respawn = ReadRespawn();
        var sessionLevel = scaling.CurrentLevel();
        var levels = new Dictionary<ZoneCell, ZoneResolution?>();
        foreach (var spawner in entities.Query<Spawner>())
        {
            // Spawned lists too: the SDK can reset and refill a list in one tick, after this pass has run.
            var cell = CellOf(spawner);
            if (!levels.TryGetValue(cell, out var resolution))
            {
                resolution = resolver.Resolve(cell);
                levels.Add(cell, resolution);
            }

            var offset = resolution is null ? 0 : ZoneLevels.Offset(resolution.Level, sessionLevel);
            if (spawner.LevelOffset != offset)
                spawner.LevelOffset = offset;
            PickList(spawner, cell, resolution, respawn);
        }
    }

    // A spawner rolls only while unspawned, so its list is set before the SDK's respawn pass reads it. A safe zone's
    // spawner is marked spawned with nothing in it, so the pass never rolls it.
    private void PickList(Spawner spawner, ZoneCell cell, ZoneResolution? resolution, Respawn respawn)
    {
        if (respawn.Spawned.Contains(spawner.RefId))
            return;

        var origin = new SpawnOrigin(cell, spawner.RefId);
        if (!_originals.TryGetValue(origin, out var original))
        {
            original = spawner.BaseId.FormId.Value;
            _originals.Add(origin, original);
        }

        if (resolution is { Zone.Spawns: false })
        {
            _closed.Add(origin);
            respawn.MarkSpawned(cell, spawner.RefId);
            return;
        }

        var list = original;
        if (resolution is not null)
        {
            _unspawned.Add(origin);
            list = _refills.ContainsKey(origin)
                ? ZoneLevels.RefillIn(resolution.Zone, original, Settings)
                : ZoneLevels.ListIn(resolution.Zone, original, spawner.RefId, resolution.Level, Settings);
        }
        if (spawner.BaseId.FormId.Value != list)
            spawner.BaseId = new FormId(list);
    }

    public void CorrectLevels() => watchdog.Run("zones.npc_levels", CorrectSpawnLevels);

    private void CorrectSpawnLevels()
    {
        var spawns = new Dictionary<SpawnOrigin, SpawnedList>();
        var resolutions = new Dictionary<ZoneCell, ZoneResolution?>();
        var respawn = ReadRespawn();
        foreach (var spawner in entities.Query<Spawner>())
        {
            if (!respawn.Spawned.Contains(spawner.RefId))
                continue;
            var cell = CellOf(spawner);
            if (!resolutions.TryGetValue(cell, out var resolution))
            {
                resolution = resolver.Resolve(cell);
                resolutions.Add(cell, resolution);
            }
            if (resolution is null)
                continue;
            var origin = new SpawnOrigin(cell, spawner.RefId);
            // A spawner never seen unspawned came spawned from the save, with the list it holds.
            var original = _originals.GetValueOrDefault(origin, spawner.BaseId.FormId.Value);
            // The SDK no longer keeps the level a spawner rolled at, so it is written here in the tick of the roll.
            if (_unspawned.Contains(origin) || spawner.Level == 0)
            {
                var rolled = (ushort)Math.Clamp(resolution.Level, ZoneLevels.Minimum, ushort.MaxValue);
                if (spawner.Level != rolled)
                    spawner.Level = rolled;
            }
            spawns[origin] =new SpawnedList(spawner.Keep(), (ushort)Math.Max(ZoneLevels.Minimum, (int)spawner.Level), resolution, original);
        }

        // A creature still in its spawner's cell is one the spawner just rolled: a weak one in a strong zone goes at once.
        var weak = new List<Npc>();
        var filled = new HashSet<SpawnOrigin>();
        foreach (var npc in entities.Query<Npc>())
        {
            if (!resolver.TryLocate(npc, out var cell))
                continue;
            var origin = new SpawnOrigin(cell, npc.SpawnerRefId);
            if (!spawns.TryGetValue(origin, out var spawn))
                continue;
            // A cell that loads after this tick's first pass can roll a safe zone's spawner before it is marked.
            if (_closed.Contains(origin)
                || ZoneLevels.Removes(spawn.Zone.Zone, npc.BaseId.FormId.Value, spawn.Original, spawn.Zone.Level, Settings))
            {
                weak.Add(npc.Keep());
                continue;
            }

            filled.Add(origin);
            if (npc.Level != spawn.Level)
                npc.Level = spawn.Level;
        }

        foreach (var npc in weak)
        {
            var shape = npc;
            entities.Delete(in shape);
        }

        // Unspawned before the respawn pass and spawned after it: the spawner rolled in this tick.
        foreach (var origin in _unspawned)
        {
            if (spawns.TryGetValue(origin, out var spawn))
                Refill(origin, spawn, filled.Contains(origin), respawn);
        }
    }

    // Only a roll of this tick is looked at, so a spawner whose creature a player killed stays empty until its cell resets.
    private void Refill(SpawnOrigin origin, SpawnedList spawn, bool filled, Respawn respawn)
    {
        var spawner = spawn.Spawner;
        var tries = _refills.GetValueOrDefault(origin);
        if (!filled && Settings.Refill.Allows(tries))
        {
            _refills[origin] = tries + 1;
            respawn.MarkUnspawned(origin.Cell, spawner.RefId);
            return;
        }

        if (!filled && tries > 0)
            logger.LogWarning("[CyrodiilRP] Spawner {Spawner:X8} in {Cell} is empty after {Tries} more rolls and stays so until its cell resets.",
                spawner.RefId, origin.Cell, tries);
        if (!_refills.Remove(origin))
            return;

        var list = ZoneLevels.ListIn(spawn.Zone.Zone, spawn.Original, spawner.RefId, spawn.Zone.Level, Settings);
        if (spawner.BaseId.FormId.Value != list)
            spawner.BaseId = new FormId(list);
    }

    // The spawners whose creatures are out, by ref id: each loaded copy of a cell keeps the ones it spawned.
    private Respawn ReadRespawn()
    {
        var spawned = new HashSet<uint>();
        var cells = new Dictionary<ZoneCell, List<CellRespawnState>>();
        foreach (var cell in entities.Query<Cell>())
        {
            if (!EntityHandle.Of(cell).TryAs<CellRespawnState>(out var state))
                continue;

            for (var i = 0; i < state.SpawnedSpawnersCount; i++)
                spawned.Add(state.GetSpawnedSpawners(i));

            var key = ZoneCell.From(cell.FullCellId);
            if (!cells.TryGetValue(key, out var states))
            {
                states = [];
                cells.Add(key, states);
            }
            states.Add(state.Keep());
        }

        return new Respawn(spawned, cells);
    }

    public bool IsSpawned(Spawner spawner) => ReadRespawn().Spawned.Contains(spawner.RefId);

    public static ZoneCell CellOf(Spawner spawner) =>
        new(spawner.Area, spawner.ParentCellKind, spawner.ParentCellX, spawner.ParentCellY);

    private readonly record struct SpawnOrigin(ZoneCell Cell, uint RefId);

    private sealed record SpawnedList(Spawner Spawner, ushort Level, ZoneResolution Zone, uint Original);

    // A cell not loaded has no state to mark: nothing rolls there until it loads.
    private sealed record Respawn(HashSet<uint> Spawned, Dictionary<ZoneCell, List<CellRespawnState>> Cells)
    {
        public void MarkSpawned(ZoneCell cell, uint refId)
        {
            if (!Cells.TryGetValue(cell, out var states))
                return;

            foreach (var state in states)
            {
                if (!state.ContainsSpawnedSpawners(in refId))
                    state.AddSpawnedSpawners(in refId);
            }
            Spawned.Add(refId);
        }

        public void MarkUnspawned(ZoneCell cell, uint refId)
        {
            if (!Cells.TryGetValue(cell, out var states))
                return;

            foreach (var state in states)
            {
                for (var i = state.SpawnedSpawnersCount - 1; i >= 0; i--)
                {
                    if (state.GetSpawnedSpawners(i) == refId)
                        state.RemoveAtSpawnedSpawners(i);
                }
            }
            Spawned.Remove(refId);
        }
    }
}
