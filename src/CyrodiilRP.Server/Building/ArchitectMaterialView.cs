namespace CyrodiilRP.Server.Building;

// A building material and how much of it the builder's pack holds.
internal sealed record ArchitectMaterialView(string Key, string Name, int Count);
