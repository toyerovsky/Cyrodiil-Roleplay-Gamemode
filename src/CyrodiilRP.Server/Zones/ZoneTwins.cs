using System.Numerics;

namespace CyrodiilRP.Server.Zones;

// A creature a spawner rolls gets a twin of the same form beside it. The twin stands a few steps off and faces another
// way, so the two do not walk as one.
internal static class ZoneTwins
{
    public const float Distance = 250f;
    public const float Turn = 137f;

    // The side differs from spawner to spawner and is the same for one spawner every time.
    public static Vector3 Beside(Vector3 position, uint spawnerRefId)
    {
        var angle = spawnerRefId * 2654435761u % 360u * (MathF.PI / 180f);
        return position + new Vector3(MathF.Cos(angle) * Distance, MathF.Sin(angle) * Distance, 0f);
    }

    public static float Facing(float rotation) => (rotation + Turn) % 360f;
}
