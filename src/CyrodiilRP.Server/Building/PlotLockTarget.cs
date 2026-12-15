using System.Numerics;

namespace CyrodiilRP.Server.Building;

// A container or door within a player's reach on a plot: whether it is locked, and whether that player may lock it.
internal sealed record PlotLockTarget(PlotRecord Plot, uint RefId, Vector3 Position, bool Locked, bool MayLock);
