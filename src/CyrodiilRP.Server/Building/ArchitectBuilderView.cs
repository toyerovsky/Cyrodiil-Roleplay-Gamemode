namespace CyrodiilRP.Server.Building;

// A character the owner lets build on the plot, as the architect page lists them.
internal sealed record ArchitectBuilderView(long Character, string Name);
