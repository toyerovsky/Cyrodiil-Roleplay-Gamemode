namespace CyrodiilRP.Server;

// A piece a new home starts with, placed the first time someone comes in: by its catalogue key, where it stands from where
// one arrives in centimetres, and its yaw in degrees.
internal sealed class HomeStartSettings
{
    public string Piece { get; set; } = string.Empty;

    public float X { get; set; }

    public float Y { get; set; }

    public float Z { get; set; }

    public float Yaw { get; set; }
}
