using CyrodiilRP.Server.Dungeons;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Archetypes;
using OblivionMP.SDK.Serverside.Items;
using OblivionMP.SDK.Serverside.Spawners;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Dimensions;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Zones;

[Service]
internal sealed partial class ZoneSpawns(IEntities entities, IDimensions dimensions, ZoneResolver resolver, DungeonRunRegistry dungeons, SessionScaling scaling, ServerRefIds refIds, LeveledListRoll lists, Inventories inventories, SystemClock clock, Watchdog watchdog, RpConfig config, ILogger logger)
{
    private readonly ZoneRespawnTimers _respawns = new();
    private readonly Dictionary<SpawnOrigin, uint> _originals = [];
    private readonly HashSet<SpawnOrigin> _unspawned = [];
    private readonly HashSet<SpawnOrigin> _closed = [];
    private uint _firstNewRefId;
    private bool _refIdsResumed;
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
        MarkNewRefIds();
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
            if (resolution is not null && WaitsForFauna(spawner, resolution.Zone, respawn))
                respawn.MarkUnspawned(cell, spawner.RefId);
            PickList(spawner, cell, resolution, respawn);
        }
    }

    // A safe zone's spawner the save holds as spawned with the game's own list was closed empty before the zone had
    // fauna, so it is opened once to roll it.
    private static bool WaitsForFauna(Spawner spawner, ZoneDefinition zone, Respawn respawn) =>
        respawn.Spawned.Contains(spawner.RefId)
        && ZoneLevels.FaunaIn(zone, spawner.BaseId.FormId.Value, spawner.RefId) is var fauna && fauna != 0
        && spawner.BaseId.FormId.Value != fauna;

    // A spawner rolls only while unspawned, so its list is set before the SDK's respawn pass reads it. A safe zone's
    // spawner is marked spawned with nothing in it, so the pass never rolls it, unless it rolls the zone's fauna.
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
            var fauna = ZoneLevels.FaunaIn(resolution.Zone, original, spawner.RefId);
            if (fauna == 0)
            {
                _closed.Add(origin);
                respawn.MarkSpawned(cell, spawner.RefId);
            }
            else if (spawner.BaseId.FormId.Value != fauna)
            {
                spawner.BaseId = new FormId(fauna);
            }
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
            // A dungeon's run can rise after its creatures were rolled (a higher character walks in): they follow it.
            var level = ReferenceEquals(resolution.Zone, DungeonRules.Zone) ? resolution.Level : spawner.Level;
            spawns[origin] = new SpawnedList(spawner.Keep(), (ushort)Math.Clamp(level, ZoneLevels.Minimum, ushort.MaxValue), resolution, original);
        }

        // A creature still in its spawner's cell is one the spawner just rolled: a weak one in a strong zone goes at once.
        var weak = new List<Npc>();
        var fresh = new List<FreshRoll>();
        var filled = new HashSet<SpawnOrigin>();
        var living = new HashSet<uint>();
        var dead = new HashSet<uint>();
        foreach (var npc in entities.Query<Npc>())
        {
            if (npc.SpawnerRefId == 0)
                continue;
            var located = resolver.TryLocate(npc, out var cell);
            // Nothing comes back in a dungeon while its run goes on.
            if (Settings.RespawnSeconds > 0 && !(located && dungeons.Find(cell.Dimension) is not null))
                (IsDead(npc) ? dead : living).Add(npc.SpawnerRefId);
            if (!located)
                continue;
            var origin = new SpawnOrigin(cell, npc.SpawnerRefId);
            var fauna = false;
            var zoneList = 0u;
            if (spawns.TryGetValue(origin, out var spawn))
            {
                zoneList = spawn.Zone.Zone.ListForm();
                fauna = ZoneLevels.FaunaIn(spawn.Zone.Zone, spawn.Original, npc.SpawnerRefId) != 0;
                // A cell that loads after this tick's first pass can roll a safe zone's spawner before it is marked.
                if (_closed.Contains(origin)
                    || !fauna && ZoneLevels.Removes(spawn.Zone.Zone, npc.BaseId.FormId.Value, spawn.Original, spawn.Zone.Level, Settings))
                {
                    weak.Add(npc.Keep());
                    continue;
                }

                filled.Add(origin);
                if (npc.Level != spawn.Level)
                    npc.Level = spawn.Level;
            }

            // The server gives its ref ids in rising order: one from this tick's mark up was made after the first pass.
            // A mark outside the server's own ids (the SDK's counter ran out) tells nothing, so no companion is made then.
            if (!fauna && Settings.Companions.Enabled && ServerRefIds.IsServerMade(_firstNewRefId) && npc.RefId >= _firstNewRefId)
                fresh.Add(new FreshRoll(npc.Keep(), zoneList));
        }

        foreach (var npc in weak)
        {
            var shape = npc;
            entities.Delete(in shape);
        }

        // Other services make creatures of their own with a spawner ref id that is no spawner's (traders, guards).
        var companions = 0;
        var held = new Dictionary<uint, uint>();
        if (fresh.Count > 0)
        {
            foreach (var spawner in entities.Query<Spawner>())
                held[spawner.RefId] = spawner.BaseId.FormId.Value;
        }
        foreach (var roll in fresh)
        {
            if (held.TryGetValue(roll.Npc.SpawnerRefId, out var list) && AddCompanion(roll.Npc, list, roll.ZoneList))
                companions++;
        }
        if (companions > 0)
            logger.LogInformation("[CyrodiilRP] zones.companions gave {Companions} of {Rolled} newly rolled creatures a companion.", companions, fresh.Count);

        if (Settings.RespawnSeconds > 0)
            RespawnTheDead(living, dead, respawn);

        // Unspawned before the respawn pass and spawned after it: the spawner rolled in this tick.
        foreach (var origin in _unspawned)
        {
            if (spawns.TryGetValue(origin, out var spawn))
                // A dungeon keeps the game's own rolls: a spawner the game left empty stays empty.
                Refill(origin, spawn, filled.Contains(origin) || ReferenceEquals(spawn.Zone.Zone, DungeonRules.Zone), respawn);
        }
    }

    private static bool IsDead(Npc npc) => EntityHandle.Of(npc).TryAs<Vitals>(out var vitals) && vitals.IsDead;

    // A spawner with only dead creatures in sight rolls again once they have lain the set time: the dead are taken
    // away and the spawner is unspawned, so the SDK's next pass fills it. A creature made by another service has a
    // spawner ref id that is no spawner's and is left alone.
    private void RespawnTheDead(HashSet<uint> living, HashSet<uint> dead, Respawn respawn)
    {
        dead.ExceptWith(living);
        var due = _respawns.FindDue(dead, clock.MonotonicMs, Settings.RespawnSeconds).ToHashSet();
        if (due.Count == 0)
            return;

        var rolling = new HashSet<uint>();
        var marked = new List<SpawnOrigin>();
        foreach (var spawner in entities.Query<Spawner>())
        {
            if (due.Contains(spawner.RefId) && respawn.Spawned.Contains(spawner.RefId))
                marked.Add(new SpawnOrigin(CellOf(spawner), spawner.RefId));
        }
        foreach (var origin in marked)
        {
            respawn.MarkUnspawned(origin.Cell, origin.RefId);
            rolling.Add(origin.RefId);
        }
        foreach (var spawner in due)
            _respawns.Forget(spawner);
        if (rolling.Count == 0)
            return;

        var gone = new List<Npc>();
        foreach (var npc in entities.Query<Npc>())
        {
            if (rolling.Contains(npc.SpawnerRefId) && IsDead(npc))
                gone.Add(npc.Keep());
        }
        foreach (var npc in gone)
        {
            var shape = npc;
            entities.Delete(in shape);
        }
        logger.LogInformation("[CyrodiilRP] zones.respawn set {Spawners} spawners to roll again and took {Dead} dead creatures away.", rolling.Count, gone.Count);
    }

    // The ref id the server gives next, read before the respawn pass. The SDK reads its saved mark on the first id it
    // gives after a start, so one id is taken then to have the mark right.
    private void MarkNewRefIds()
    {
        if (!_refIdsResumed)
        {
            refIds.Next();
            _refIdsResumed = true;
        }
        _firstNewRefId = entities.World.As<ServerRefIdMark>().NextServerRefId;
    }

    // The companion is its spawner's creature too: a cell reset takes both away, and the spawner counts as filled by
    // either. "list" is the list the spawner holds, "zoneList" the zone's own or 0.
    private bool AddCompanion(Npc npc, uint list, uint zoneList)
    {
        if (!entities.TryGetScope(EntityHandle.Of(npc), out Cell cell))
            return false;

        // Read before the companion is made: making an entity can move the one it stands beside.
        var spawner = npc.SpawnerRefId;
        var form = npc.BaseId.FormId.Value;
        var position = npc.Position;
        var rotation = npc.Rotation;
        var level = npc.Level;
        var worn = EntityHandle.Of(npc).As<Equipment>();
        var seeded = worn.IsServerSeeded;
        var items = new List<InventoryEntry>(worn.ItemsCount);
        for (var i = 0; i < worn.ItemsCount; i++)
            items.Add(worn.GetItems(i));

        var people = ZonePeople.Game;
        var other = ZoneCompanions.KindFor(form, zoneList != 0 && list == zoneList, Settings.Companions, people) switch
        {
            ZoneCompanionKind.Nobody => 0u,
            ZoneCompanionKind.SameForm => form,
            ZoneCompanionKind.OtherPerson => ZoneCompanions.OtherPerson(form, Rolled(list, level), people),
            // A list that rolls one kind only at this level leaves one more of the same.
            ZoneCompanionKind.OtherCreature => ZoneCompanions.OtherCreature(form, Rolled(list, level), Settings.Companions, people) is var found and not 0 ? found : form,
        };
        if (other == 0)
            return false;

        var companion = entities.Create<Npc>(cell, cell.MasterClient);
        companion.RefId = refIds.Next();
        companion.SpawnerRefId = spawner;
        companion.BaseId = new FormId(other);
        companion.Position = ZoneCompanions.Beside(position, spawner);
        companion.Rotation = ZoneCompanions.Facing(rotation);
        companion.Level = level;

        var outfit = EntityHandle.Of(companion).As<Equipment>();
        if (other != form)
        {
            RollInventory(other, level, outfit);
            return true;
        }
        foreach (var item in items)
            outfit.AddItems(item);
        if (seeded)
            outfit.IsServerSeeded = true;
        return true;
    }

    // What the list gives when rolled a few times at this level.
    private IEnumerable<uint> Rolled(uint list, int level)
    {
        for (var roll = 0; roll < ZoneCompanions.Rolls; roll++)
        {
            foreach (var creature in lists.Roll(new FormId(list), level, 1).Creatures)
                yield return creature.Form.Value;
        }
    }

    // What the SDK gives a creature it rolls itself: the items of its template, the leveled ones rolled. A form no
    // client has reported yet has no template and gets what the game gives it.
    private void RollInventory(uint form, int level, Equipment into)
    {
        NpcTemplate? known = null;
        foreach (var template in entities.Query<NpcTemplate>())
        {
            if (template.Id.Value != form)
                continue;
            known = template.Keep();
            break;
        }
        if (known is not { } found)
        {
            logger.LogWarning("[CyrodiilRP] zones.companions: creature {Form:X8} has no template yet, its items are not rolled.", form);
            return;
        }

        var itemLevel = ZoneCompanions.InventoryLevel(found.Level, found.PcLevelOffset, found.CalcMin, found.CalcMax, level);
        for (var index = 0; index < found.ItemsCount; index++)
        {
            var item = found.GetItems(index);
            var count = Math.Abs(item.Count);
            if (item.Kind != FormType.LeveledItem)
            {
                inventories.Add(into, new InventoryEntry(item.Form, count, 0));
                continue;
            }
            var roll = lists.Roll(item.Form, itemLevel, count);
            foreach (var missing in roll.MissingLists)
                logger.LogError("[CyrodiilRP] zones.companions: creature {Form:X8} names the leveled list {List:X8}, which is unknown and rolls nothing.", form, missing.Value);
            foreach (var rolled in roll.Items)
                inventories.Add(into, new InventoryEntry(rolled.Form, rolled.Count, 0));
        }
        if (into.ItemsCount > 0)
            into.IsServerSeeded = true;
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

    public ZoneCell CellOf(Spawner spawner) =>
        new(spawner.Area, spawner.ParentCellKind, spawner.ParentCellX, spawner.ParentCellY, dimensions.GetEntityDimension(EntityHandle.Of(spawner)));

    private readonly record struct SpawnOrigin(ZoneCell Cell, uint RefId);

    private readonly record struct FreshRoll(Npc Npc, uint ZoneList);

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
