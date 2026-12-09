using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Dungeons;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Server;

// The reward chest of a dungeon run: what its token is called, how many prizes each character of the run takes from it,
// how long a run whose creatures never showed waits before its chest stands, the loot tables, and each
// zone's odds of a standard, an epic and a legendary chest. A run belongs to the zone its interior lies in (the
// sewers), else the zone its characters came from outside; one that came from none, or from a zone without odds of its
// own, takes the default zone's.
internal sealed class DelveSettings
{
    public const string DefaultZone = "default";

    // A zone entry that fills the gaps between the regions is its region in all but its id (zones.md).
    public const string FallbackSuffix = "-fallback";

    private const int MostPrizesEach = 10;

    public bool Enabled { get; set; } = true;

    public string TokenName { get; set; } = "Spoils of the Delve";

    // The prizes of a share of a standard chest; an epic one gives one more, a legendary one two more.
    public int PrizesEach { get; set; } = 3;

    public int OpenAfterSeconds { get; set; } = 120;

    public Dictionary<string, List<GoodieLoot>> Tables { get; set; } = new(DelveLoots.Shipped.Tables, StringComparer.Ordinal);

    public Dictionary<string, DelveZoneTiers> Zones { get; set; } = new(DelveLoots.Shipped.Zones, StringComparer.Ordinal);

    public int OpenAfterMs => OpenAfterSeconds * 1000;

    public DelveZoneTiers OddsFor(string? zone)
    {
        if (zone is null)
            return Zones[DefaultZone];

        if (Zones.TryGetValue(zone, out var odds))
            return odds;

        return zone.EndsWith(FallbackSuffix, StringComparison.Ordinal) && Zones.TryGetValue(zone[..^FallbackSuffix.Length], out var region)
            ? region
            : Zones[DefaultZone];
    }

    // A wrong value stops the mod at start.
    public void RequireValid(ItemCatalog catalog)
    {
        if (string.IsNullOrWhiteSpace(TokenName))
            throw new InvalidOperationException("server/config.json: delve.tokenName is empty.");

        if (PrizesEach is < 1 or > MostPrizesEach)
            throw new InvalidOperationException($"server/config.json: delve.prizesEach is {PrizesEach}, not between 1 and {MostPrizesEach}.");

        if (OpenAfterSeconds < 1)
            throw new InvalidOperationException($"server/config.json: delve.openAfterSeconds is {OpenAfterSeconds}, below 1.");

        foreach (var (name, table) in Tables)
            LootTableRules.RequireValid($"delve.tables.{name}", table, catalog, LootLists.Shipped);

        if (!Zones.ContainsKey(DefaultZone))
            throw new InvalidOperationException($"server/config.json: delve.zones has no '{DefaultZone}', which a run from any other zone takes.");

        foreach (var (zone, odds) in Zones)
        {
            DelveTierOdds[] tiers = [odds.Standard, odds.Epic, odds.Legendary];
            if (tiers.Any(tier => tier.Weight < 0) || tiers.Sum(tier => tier.Weight) == 0)
                throw new InvalidOperationException($"server/config.json: delve.zones.{zone} has a weight below 0, or no weight at all.");

            foreach (var tier in tiers)
            {
                if (!Tables.ContainsKey(tier.Table))
                    throw new InvalidOperationException($"server/config.json: delve.zones.{zone} names the table '{tier.Table}', which delve.tables does not have.");
            }
        }
    }
}
