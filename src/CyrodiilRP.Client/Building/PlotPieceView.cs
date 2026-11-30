namespace CyrodiilRP.Client.Building;

// A piece on the plot built on as the architect page lists it: its id, its catalogue key, which names it, and whether it
// blocks whoever walks into it.
internal sealed record PlotPieceView(long Id, string Key, bool Collides);
