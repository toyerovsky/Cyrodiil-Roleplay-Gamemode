namespace CyrodiilRP.Server;

// A doorway of a house's shell: the door in it, where one arrives through it (centimetres from the shell's first arrival)
// and with what heading (radians, the game's), and where the town's door into it stands on the building, along the
// building's own axes (NaN where that is not known).
internal sealed class HouseShellDoorSettings
{
    public HomeStartSettings Door { get; set; } = new();

    public float ArriveX { get; set; }

    public float ArriveY { get; set; }

    public float ArriveZ { get; set; }

    public float Heading { get; set; }

    public float OutsideX { get; set; } = float.NaN;

    public float OutsideY { get; set; } = float.NaN;

    public bool HasOutside => float.IsFinite(OutsideX) && float.IsFinite(OutsideY);
}
