namespace CyrodiilRP.Data.Building;

// A builder of a plot as it is read back: the plot, the character and the character's full name.
public sealed record PlotBuilderName(long PlotId, long CharacterId, string Name);
