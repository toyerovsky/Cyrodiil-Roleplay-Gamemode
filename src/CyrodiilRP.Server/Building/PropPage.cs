namespace CyrodiilRP.Server.Building;

// A page of what a search found. Total: every prop it found, First: the place of the page's first among them.
internal sealed record PropPage(int Total, int First, IReadOnlyList<CatalogProp> Props);
