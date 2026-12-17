using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Building;

// The plot architect mode builds on. Width and Depth in tiles, HeightMetres rounded.
// MostPieces: how many it holds for this builder, 0 for no most of its own (the staff on duty). Owner: the builder owns it,
// and Builders, SharedWithFaction and HasFaction are theirs to change (empty and false for anyone else), the plot outside's for
// a home. IsHome: the plot is a home, built on anywhere inside. Home: the interior of the plot's home (or of the home itself)
// by its key, empty while the plot has none. ForSale and SalePrice: the plot outside is offered at that price, its sign
// standing; MostSalePrice: the most an owner may ask.
internal sealed record ArchitectPlotView(long Id, PlotKind Kind, int Width, int Depth, int HeightMetres, int Price, int WeeklyTax, int Pieces,
    int MostPieces, bool Owner, IReadOnlyList<ArchitectBuilderView> Builders, bool SharedWithFaction, bool HasFaction, bool IsHome, string Home,
    bool ForSale, int SalePrice, int MostSalePrice);
