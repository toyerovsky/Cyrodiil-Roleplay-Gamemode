namespace CyrodiilRP.Server.Building;

// What one change did to a plot's pieces: the ones it placed or changed, as they now stand, and the ids of the ones it
// took away.
internal sealed record PiecesChange(PlotRecord Plot, IReadOnlyList<PlotObjectRecord> Stood, IReadOnlyList<long> Gone);
