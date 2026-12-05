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

    public static GoodieCard Roll(IReadOnlyList<GoodieLoot> table, Func<double> next)
    {
        var loot = Pick(table, next());
        return new GoodieCard(loot, CountOf(loot, next()));
    }

    private static void RequireRoll(double roll)
    {
        if (roll is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(roll), roll, "A roll is from 0 up to, not including, 1.");
    }
}
