namespace CyrodiilRP.Data;

// A piece placed on a plot, by its key in the building catalogue. X, Y and Z: where its mesh's origin stands, in
// centimetres. Pitch, Yaw and Roll: its turn in degrees, as the game's rotators. RefId: the game's object the server made
// for a piece of furniture or a container, null for a mesh. Collides: a mesh blocks whoever walks into it (a plant may
// not), the game's own objects collide in their own way.
public sealed class PlotObject
{
    public long Id { get; set; }

    public long PlotId { get; set; }

    public required string Piece { get; set; }

    public float X { get; set; }

    public float Y { get; set; }

    public float Z { get; set; }

    public float Pitch { get; set; }

    public float Yaw { get; set; }

    public float Roll { get; set; }

    public PlotObjectState State { get; set; }

    public long? RefId { get; set; }

    public bool Collides { get; set; }

    public required string PlacedByRef { get; set; }

    // The building materials paid for it, "iron:1,plank:2", empty for none (placed by the staff on duty, or before costs).
    public string Paid { get; set; } = string.Empty;

    public DateTimeOffset PlacedAt { get; set; }
}
