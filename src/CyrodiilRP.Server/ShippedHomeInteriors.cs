namespace CyrodiilRP.Server;

// The interiors a plot's home is chosen from: the game's houses for sale the remaster ships a level of, bare until bought,
// and a farmhouse of Aleswell to start a home of one's own in. Each covers its cells, and one arrives where the game's door
// from the town puts the player (Oblivion.esm, the town door's XTEL).
internal static class ShippedHomeInteriors
{
    public static List<HomeInteriorSettings> All() =>
    [
        Interior("shack", "Waterfront shack", ["0x000477C8"], "0x000477F2", 2077.5f, 2123.4f, 7057.8f, -1.571f),
        Interior("bravil", "Bravil house", ["0x0002FF48"], "0x0002FFBD", 3.2f, -435.1f, -216.8f, -0.1f),
        Interior("leyawiin", "Leyawiin house", ["0x0003052C"], "0x000305C5", 152.7f, -349.9f, -114.9f, 0.029f),
        Interior("cheydinhal", "Cheydinhal house", ["0x00030423"], "0x0003049E", 384.3f, 0.5f, -206.9f, -1.542f),
        Interior("bruma", "Bruma house", ["0x000302EA"], "0x000303B8", -268.5f, -277.2f, -156.1f, 0.029f),
        Interior("arborwatch", "Arborwatch", ["0x00000823", "0x00026056", "0x00026057"], "0x00023FF7", -225.2f, -508.7f, 0f, 0f),
        Interior("aleswell", "Aleswell farmhouse", ["0x0002F7D4"], "0x0002F85D", 2223.3f, 1581.6f, 7093.8f, 0f),
    ];

    private static HomeInteriorSettings Interior(string key, string name, List<string> cells, string door, float x, float y, float z, float heading) =>
        new() { Key = key, Name = name, Picture = key, Cells = cells, Door = door, X = x, Y = y, Z = z, Heading = heading };
}
