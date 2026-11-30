namespace CyrodiilRP.Server.Building;

// What a search of the page found. Ready: false while the server still reads the catalog, then nothing is found.
internal sealed record ArchitectFoundView(int Ask, bool Ready, int Total, int First, IReadOnlyList<ArchitectPropView> Props);
