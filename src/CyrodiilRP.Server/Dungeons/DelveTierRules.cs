using CyrodiilRP.Common.Goodies;

namespace CyrodiilRP.Server.Dungeons;

internal static class DelveTierRules
{
    // The prizes a share of a chest holds: a standard chest's, one more for an epic one, two more for a legendary one.
    public static int PrizesOf(int standardPrizes, DelveTier tier) => standardPrizes + tier switch
    {
        DelveTier.Standard => 0,
        DelveTier.Epic => 1,
        DelveTier.Legendary => 2,
    };

    // roll is from 0 up to, not including, 1.
    public static DelveTier Pick(DelveZoneTiers odds, double roll)
    {
        if (roll is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(roll), roll, "A roll is from 0 up to, not including, 1.");

        var at = roll * (odds.Standard.Weight + odds.Epic.Weight + odds.Legendary.Weight);
        if (at < odds.Standard.Weight)
            return DelveTier.Standard;

        return at - odds.Standard.Weight < odds.Epic.Weight ? DelveTier.Epic : DelveTier.Legendary;
    }

    public static DelveTierOdds OddsOf(DelveZoneTiers odds, DelveTier tier) => tier switch
    {
        DelveTier.Standard => odds.Standard,
        DelveTier.Epic => odds.Epic,
        DelveTier.Legendary => odds.Legendary,
    };

    // The zone most of the run's characters came from outside, the first named on a tie; null when none came from one.
    public static string? ZoneOf(IEnumerable<string?> cameFrom) =>
        cameFrom
            .OfType<string>()
            .Select((zone, order) => new ZoneSeen(zone, order))
            .GroupBy(seen => seen.Zone, StringComparer.Ordinal)
            .OrderByDescending(zone => zone.Count())
            .ThenBy(zone => zone.Min(seen => seen.Order))
            .Select(zone => zone.Key)
            .FirstOrDefault();

    private sealed record ZoneSeen(string Zone, int Order);
}
