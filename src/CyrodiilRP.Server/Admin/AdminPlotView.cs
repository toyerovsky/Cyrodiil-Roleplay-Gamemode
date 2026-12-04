namespace CyrodiilRP.Server.Admin;

// A plot in the admin panel's Plots tab: where it is (its area and its first tile), its kind, size and height, its price
// and tax a week, its owner (null for nobody) and their name, whether it is for sale while nobody owns it, how many pieces
// stand on it, who builds there besides the owner, and whether it is shared with the owner's faction.
internal sealed record AdminPlotView(
    long Id,
    string Area,
    int TileX,
    int TileY,
    string Kind,
    int Width,
    int Depth,
    int HeightMetres,
    int Price,
    int WeeklyTax,
    long? Owner,
    string? OwnerName,
    bool ForSale,
    int Pieces,
    IReadOnlyList<AdminPlotBuilderView> Builders,
    bool SharedWithFaction);
