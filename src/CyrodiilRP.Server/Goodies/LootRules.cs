using CyrodiilRP.Common.Goodies;

namespace CyrodiilRP.Server.Goodies;

internal static class LootRules
{
    // One line an item and rarity, the rarest first, then by name.
    public static IReadOnlyList<LootPrize> Merge(IEnumerable<LootPrize> prizes) =>
        prizes
            .GroupBy(prize => new LootLine(prize.Id, prize.Rarity))
            .Select(line => line.First() with { Count = line.Sum(prize => prize.Count) })
            .OrderByDescending(prize => prize.Rarity)
            .ThenBy(prize => prize.Name, StringComparer.Ordinal)
            .ToList();

    public static GoodieRarity Best(IReadOnlyCollection<LootPrize> prizes)
    {
        if (prizes.Count == 0)
            throw new ArgumentException("Nothing was given, so nothing is the best.", nameof(prizes));

        return prizes.Max(prize => prize.Rarity);
    }

    private sealed record LootLine(string Id, GoodieRarity Rarity);
}
