namespace CyrodiilRP.Server.Building;

// A locked container or door: the plot it stands on, or whose home it is in, and its reference's id there.
internal readonly record struct PlotLockKey(long PlotId, uint RefId);
