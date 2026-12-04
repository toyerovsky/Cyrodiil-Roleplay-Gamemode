namespace CyrodiilRP.Server.Building;

// A character the owner of a plot let build on it, and the character's full name.
internal sealed record PlotBuilderRecord(long PlotId, long CharacterId, string Name);
