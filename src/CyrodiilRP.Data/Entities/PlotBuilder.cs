namespace CyrodiilRP.Data;

// A character the owner of a plot let build on it.
public sealed class PlotBuilder
{
    public long PlotId { get; set; }

    public long CharacterId { get; set; }

    public DateTimeOffset AddedAt { get; set; }
}
