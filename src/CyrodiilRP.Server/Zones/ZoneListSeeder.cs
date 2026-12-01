using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Serverside.Archetypes;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Zones;

// The server knows a leveled list only once a client reported it from a loaded cell, and a spawner sent to a list
// nobody reported yet rolls nothing. So the mode creates the lists its zones roll itself. The world's save keeps
// them, and a list a client reports first is the same list, so the check repeats instead of running once.
[Service]
internal sealed partial class ZoneListSeeder(IEntities entities, RpConfig config, Timers timers, ILogger logger)
{
    private static readonly TimeSpan Period = TimeSpan.FromSeconds(5);

    private IReadOnlyList<ZoneCreatureList> _lists = [];

    private void Start()
    {
        if (!config.Zones.Enabled || !config.Zones.RegisterLists)
            return;

        _lists = ZoneCreatureLists.For(config.Zones, ZoneCreatureLists.Game);
        foreach (var missing in ZoneCreatureLists.Missing(config.Zones, _lists))
            logger.LogError("[CyrodiilRP] zones.lists: the zones roll the leveled list {List:X8}, which is neither in game-lists.json nor in zones.ownLists. Its spawners stay empty until a client reports it.", missing);
        timers.RunEvery("zones.lists", Period, Keep);
    }

    private void Keep()
    {
        var known = new Dictionary<uint, LeveledListTemplate>();
        foreach (var template in entities.Query<LeveledListTemplate>())
            known.TryAdd(template.Id.Value, template.Keep());

        var written = 0;
        foreach (var list in _lists)
        {
            if (!known.TryGetValue(list.FormId(), out var template))
                Write(entities.Create<LeveledListTemplate>(), list);
            // A list of our own follows the config, so one the save holds from an earlier config is written anew.
            else if (ZoneOwnList.IsOurs(list.FormId()) && !Holds(template, list))
                Write(template, list);
            else
                continue;
            written++;
        }

        if (written > 0)
            logger.LogInformation("[CyrodiilRP] zones.lists wrote {Written} of {Lists} leveled lists", written, _lists.Count);
    }

    private static void Write(LeveledListTemplate template, ZoneCreatureList list)
    {
        template.Id = new FormId(list.FormId());
        template.ChanceNone = (byte)list.ChanceNone;
        template.CalcAllLevels = list.AllLevels;
        template.CalcEachCount = list.EachCount;
        template.ClearEntries();
        foreach (var entry in list.Entries)
        {
            var item = ItemOf(entry);
            template.AddEntries(in item);
        }
    }

    private static bool Holds(LeveledListTemplate template, ZoneCreatureList list)
    {
        if (template.ChanceNone != list.ChanceNone || template.CalcAllLevels != list.AllLevels || template.CalcEachCount != list.EachCount
            || template.EntriesCount != list.Entries.Count)
            return false;
        for (var index = 0; index < list.Entries.Count; index++)
        {
            var held = template.GetEntries(index);
            var wanted = ItemOf(list.Entries[index]);
            if (held.Level != wanted.Level || held.Count != wanted.Count || held.Form.Value != wanted.Form.Value || held.Kind != wanted.Kind)
                return false;
        }
        return true;
    }

    private static LeveledListItem ItemOf(ZoneCreatureListEntry entry) => new((ushort)entry.Level, (ushort)entry.Count, new FormId(entry.FormId()), entry.Kind switch
    {
        ZoneListEntryKind.Creature => FormType.Creature,
        ZoneListEntryKind.Npc => FormType.NPC,
        ZoneListEntryKind.List => FormType.LeveledCreature,
    });
}
