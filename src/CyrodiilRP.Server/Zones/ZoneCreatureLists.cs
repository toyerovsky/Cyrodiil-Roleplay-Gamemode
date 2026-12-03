using System.Text.Json;
using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Server.Zones;

// The leveled creature lists the zones roll: the game's from game-lists.json (tools/generate-zone-lists.py writes
// it from the catalog) and the mode's own from the config.
internal static class ZoneCreatureLists
{
    public const string Resource = "zone-game-lists.json";

    public static IReadOnlyList<ZoneCreatureList> Game { get; } = Load(EmbeddedData.Read(Resource));

    public static IReadOnlyList<ZoneCreatureList> Load(string json) =>
        JsonSerializer.Deserialize(json, ZoneListJson.Default.ListZoneCreatureList) ?? throw new FormatException("The game's creature lists are empty.");

    public static IReadOnlyList<ZoneCreatureList> For(ZoneSettings settings, IReadOnlyList<ZoneCreatureList> game) =>
        [.. game, .. settings.OwnLists.Select(Own)];

    // Every entry sits "weight" times in the list, which is how a leveled list weighs its entries.
    private static ZoneCreatureList Own(ZoneOwnList own) => new(own.Id, own.Note, 0, true, false,
        own.Entries.SelectMany(entry => Enumerable.Repeat(
            new ZoneCreatureListEntry(entry.Level, 1, entry.Form, entry.List ? ZoneListEntryKind.List : ZoneListEntryKind.Creature), entry.Weight)).ToList());

    // The lists the zones can send a spawner to, and those they nest, that "lists" lacks.
    public static IReadOnlyList<uint> Missing(ZoneSettings settings, IReadOnlyList<ZoneCreatureList> lists)
    {
        var known = lists.ToDictionary(list => list.FormId());
        var open = new Stack<uint>(settings.Lists.Select(swap => swap.ToForm())
            .Concat(settings.Entries.Select(zone => zone.ListForm()))
            .Concat(settings.Entries.Select(zone => zone.Fauna?.ListForm() ?? 0))
            .Append(settings.Refill.Tries > 0 ? settings.Refill.ListForm() : 0)
            .Where(list => list != 0));
        var seen = new HashSet<uint>();
        var missing = new List<uint>();
        while (open.TryPop(out var id))
        {
            if (!seen.Add(id))
                continue;
            if (!known.TryGetValue(id, out var list))
            {
                missing.Add(id);
                continue;
            }
            foreach (var entry in list.Entries.Where(entry => entry.Kind == ZoneListEntryKind.List))
                open.Push(entry.FormId());
        }
        return missing;
    }
}
