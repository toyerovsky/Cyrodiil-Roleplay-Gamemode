using System.Text.Json;
using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Server.Goodies;

// The game's leveled item lists a loot line may name as "list:<editor id>", rolled as the game rolls them: from the
// entries at or below the level, at most MostLevelsBelow under the highest of them, and only the highest ones unless
// the list counts all levels. A nested list is rolled at the same level, its count times the entry's.
internal static class LootLists
{
    public const string Resource = "loot-lists.json";
    public const string Prefix = "list:";
    public const int MostLevelsBelow = 8;

    public static IReadOnlyDictionary<string, LootList> Shipped { get; } = Load(EmbeddedData.Read(Resource));

    public static IReadOnlyDictionary<string, LootList> Load(string json) =>
        (JsonSerializer.Deserialize(json, LootListJson.Default.ListLootList) ?? throw new FormatException("The game's loot lists are empty."))
        .ToDictionary(list => list.EditorId, StringComparer.Ordinal);

    public static string? ListOf(string item) => item.StartsWith(Prefix, StringComparison.Ordinal) ? item[Prefix.Length..] : null;

    // roll gives numbers from 0 up to, not including, 1.
    public static LootDraw Draw(IReadOnlyDictionary<string, LootList> lists, string name, int level, Func<double> roll)
    {
        var list = lists[name];
        if (list.ChanceNone > 0)
            throw new InvalidOperationException($"The loot list {name} may give nothing, which a prize cannot.");

        var candidates = CandidatesOf(list, level);
        if (candidates.Count == 0)
            throw new InvalidOperationException($"The loot list {name} has nothing at level {level}.");

        var entry = candidates[Math.Min(candidates.Count - 1, (int)(roll() * candidates.Count))];
        if (entry.Kind == LootListEntryKind.Item)
            return new LootDraw(entry.Form, entry.Count);

        var nested = Draw(lists, entry.Form, level, roll);
        return nested with { Count = nested.Count * entry.Count };
    }

    // Whether every roll of the list at the level gives an item.
    public static bool AlwaysGives(IReadOnlyDictionary<string, LootList> lists, string name, int level) =>
        lists.TryGetValue(name, out var list) && list.ChanceNone == 0 && CandidatesOf(list, level) is { Count: > 0 } candidates
        && candidates.All(entry => entry.Kind == LootListEntryKind.Item || AlwaysGives(lists, entry.Form, level));

    // The items a roll of the list at the level can give.
    public static IReadOnlySet<string> ItemsOf(IReadOnlyDictionary<string, LootList> lists, string name, int level)
    {
        var items = new HashSet<string>(StringComparer.Ordinal);
        var open = new Stack<string>([name]);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (open.TryPop(out var at))
        {
            if (!seen.Add(at))
                continue;

            foreach (var entry in CandidatesOf(lists[at], level))
            {
                if (entry.Kind == LootListEntryKind.Item)
                    items.Add(entry.Form);
                else
                    open.Push(entry.Form);
            }
        }

        return items;
    }

    private static List<LootListEntry> CandidatesOf(LootList list, int level)
    {
        var reached = list.Entries.Where(entry => entry.Level <= level).ToList();
        if (reached.Count == 0)
            return reached;

        var highest = reached.Max(entry => entry.Level);
        return list.AllLevels
            ? reached.Where(entry => entry.Level >= highest - MostLevelsBelow).ToList()
            : reached.Where(entry => entry.Level == highest).ToList();
    }
}
