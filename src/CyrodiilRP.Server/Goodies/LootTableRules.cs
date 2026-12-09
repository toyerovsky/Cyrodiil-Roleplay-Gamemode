using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Server.Goodies;

internal static class LootTableRules
{
    public const int MostLevel = 50;

    // A wrong line stops the mod at start. where: the table's place in server/config.json, such as goodies.loot.
    public static void RequireValid(string where, IReadOnlyList<GoodieLoot> table, ItemCatalog catalog, IReadOnlyDictionary<string, LootList> lists)
    {
        if (table.Count == 0)
            throw new InvalidOperationException($"server/config.json: {where} is empty, so it would give nothing.");

        foreach (var loot in table)
        {
            if (loot.Level is < 1 or > MostLevel)
                throw new InvalidOperationException($"server/config.json: {where} {loot.Item} has level {loot.Level}, not between 1 and {MostLevel}.");

            if (LootLists.ListOf(loot.Item) is { } list)
                RequireValidList(where, list, loot.Level, catalog, lists);
            else if (!loot.Item.StartsWith(KnownItems.CustomPrefix, StringComparison.Ordinal) && !Knows(catalog, loot.Item))
                throw new InvalidOperationException($"server/config.json: {where} names {loot.Item}, which the item catalogue does not have.");

            if (loot.Weight < 1)
                throw new InvalidOperationException($"server/config.json: {where} {loot.Item} has weight {loot.Weight}, below 1.");

            if (loot.Min < 1)
                throw new InvalidOperationException($"server/config.json: {where} {loot.Item} has min {loot.Min}, below 1.");

            if (loot.Max < loot.Min)
                throw new InvalidOperationException($"server/config.json: {where} {loot.Item} has max {loot.Max}, below its min {loot.Min}.");
        }
    }

    private static void RequireValidList(string where, string list, int level, ItemCatalog catalog, IReadOnlyDictionary<string, LootList> lists)
    {
        if (!lists.ContainsKey(list))
            throw new InvalidOperationException($"server/config.json: {where} names the list {list}, which the game's loot lists do not have.");

        if (!LootLists.AlwaysGives(lists, list, level))
            throw new InvalidOperationException($"server/config.json: {where} names the list {list}, which may give nothing at level {level}.");

        var unknown = LootLists.ItemsOf(lists, list, level).Where(item => !Knows(catalog, item)).ToList();
        if (unknown.Count > 0)
            throw new InvalidOperationException(
                $"server/config.json: {where} names the list {list}, which at level {level} can give {string.Join(", ", unknown)}, unknown to the item catalogue.");
    }

    private static bool Knows(ItemCatalog catalog, string id) => catalog.All.Any(item => item.Id.Equals(id, StringComparison.Ordinal));
}
