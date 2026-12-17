namespace CyrodiilRP.Server.Building;

// A container or door on a plot, or in its home, that is locked or unlocked with others of its group.
internal sealed record PlotLockThing(PlotRecord Plot, uint RefId);
