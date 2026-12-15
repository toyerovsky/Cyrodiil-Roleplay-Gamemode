namespace CyrodiilRP.Data;

// A container or door on a plot, or inside its home, that only those who may build on the plot open. RefId is the
// reference's id in the plot's world: a home's copy of an interior has the interior's own ids, so the plot tells apart
// the same chest in two homes.
public sealed class PlotLock
{
    public long PlotId { get; set; }

    public long RefId { get; set; }

    public long LockedByCharacterId { get; set; }

    public DateTimeOffset LockedAt { get; set; }
}
