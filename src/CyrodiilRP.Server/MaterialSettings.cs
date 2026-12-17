namespace CyrodiilRP.Server;

// A building material: its key in the pieces' costs, the name players read, and the items that count as it, a game item
// as "0x0001234A" or a mod's custom item as "custom:<key>" (any of them pays, the first given back).
internal sealed class MaterialSettings
{
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public List<string> Items { get; set; } = [];
}
