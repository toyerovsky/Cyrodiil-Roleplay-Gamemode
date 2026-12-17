namespace CyrodiilRP.Server.Building;

// Who may buy a plot at its sign. Nothing here reads the world or moves gold.
internal static class PlotSaleRules
{
    // How far from a plot's sign its window stays open, in centimetres.
    public const float WalkAway = 500f;

    public const int WalkAwayMetres = (int)(WalkAway / 100f);

    public static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(1);

    public static PlotStanding StandingOf(PlotRecord plot, long characterId) => plot.OwnerCharacterId switch
    {
        null when !plot.ForSale => PlotStanding.NotForSale,
        null => PlotStanding.ForSale,
        var owner when owner == characterId => PlotStanding.Yours,
        _ when plot.ForSale => PlotStanding.ForSale,
        _ => PlotStanding.Taken,
    };

    // A home has none. One owned stands at its plot only while its owner offers it; one nobody owns always, for sale or not.
    public static bool ShowsSign(PlotRecord plot) => !plot.IsHome && (plot.OwnerCharacterId is null || plot.ForSale);

    // The price an owner may ask: at least 1 gold, at most what a purse holds.
    public const int MostPrice = 10_000_000;

    public static bool IsPrice(int price) => price is >= 1 and <= MostPrice;

    // Owned: how many plots the buyer owns now. Most: how many a character may own.
    public static SaleVerdict Judge(PlotRecord plot, long characterId, int owned, int most, int gold) => StandingOf(plot, characterId) switch
    {
        PlotStanding.Taken => SaleVerdict.Taken,
        PlotStanding.Yours => SaleVerdict.Yours,
        PlotStanding.NotForSale => SaleVerdict.NotForSale,
        PlotStanding.ForSale when owned >= most => SaleVerdict.TooMany,
        PlotStanding.ForSale when gold < plot.Price => SaleVerdict.TooPoor,
        PlotStanding.ForSale => SaleVerdict.Accepted,
    };
}
