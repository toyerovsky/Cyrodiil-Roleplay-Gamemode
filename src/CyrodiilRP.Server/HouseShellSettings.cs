namespace CyrodiilRP.Server;

// The shell of a house's interior: the editor ids of the game's buildings it is the inside of, the name of the game's own
// interior it was read from, its doorways (the first is where its meshes are placed from) and the meshes, each where it
// stands from the spot the first doorway puts one.
internal sealed class HouseShellSettings
{
    public List<string> Buildings { get; set; } = [];

    public string Name { get; set; } = string.Empty;

    public List<HouseShellDoorSettings> Doors { get; set; } = [];

    public List<HomeStartSettings> Pieces { get; set; } = [];
}
