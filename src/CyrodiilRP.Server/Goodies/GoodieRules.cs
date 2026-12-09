namespace CyrodiilRP.Server.Goodies;

internal static class GoodieRules
{
    // roll is from 0 up to, not including, 1.
    public static GoodieLoot Pick(IReadOnlyList<GoodieLoot> table, double roll)
    {
        RequireRoll(roll);
        var at = roll * table.Sum(loot => loot.Weight);
        foreach (var loot in table)
        {
            if (at < loot.Weight)
                return loot;
            at -= loot.Weight;
        }

        // Rounding can leave a roll just under 1 past the last weight.
        return table[^1];
    }

    public static int CountOf(GoodieLoot loot, double roll)
    {
        RequireRoll(roll);
        return Math.Min(loot.Max, loot.Min + (int)(roll * (loot.Max - loot.Min + 1)));
    }

    // A line naming a leveled list gives what the list rolls, as many times the line's count.
    public static GoodieCard Roll(IReadOnlyList<GoodieLoot> table, Func<double> next, IReadOnlyDictionary<string, LootList> lists)
    {
        var loot = Pick(table, next());
        var count = CountOf(loot, next());
        if (LootLists.ListOf(loot.Item) is not { } list)
            return new GoodieCard(loot, count);

        var drawn = LootLists.Draw(lists, list, loot.Level, next);
        return new GoodieCard(loot with { Item = drawn.Item }, drawn.Count * count);
    }

    private static void RequireRoll(double roll)
    {
        if (roll is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(roll), roll, "A roll is from 0 up to, not including, 1.");
    }
}
