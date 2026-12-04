using System.Numerics;

namespace CyrodiilRP.Server.Zones;

// A spot in the outside world where a character comes back after dying: a village, an inn, the stables at a city's
// gate. Position in Unreal's centimetres, yaw in degrees.
internal sealed class ZoneSafePlace
{
    private const int Axes = 3;

    public string Note { get; set; } = string.Empty;
    public float[] Position { get; set; } = [];
    public float Yaw { get; set; }

    public Vector3 At() => new(Position[0], Position[1], Position[2]);

    public bool IsValid() => Position.Length == Axes && Position.All(float.IsFinite) && float.IsFinite(Yaw);
}
