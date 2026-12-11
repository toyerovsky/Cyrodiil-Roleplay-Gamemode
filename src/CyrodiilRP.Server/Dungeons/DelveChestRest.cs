using System.Numerics;

namespace CyrodiilRP.Server.Dungeons;

// Where the delve chest's object stands, and its pitch and roll in degrees, tilted to the ground under it.
internal sealed record DelveChestRest(Vector3 Position, float Pitch, float Roll)
{
    public static DelveChestRest Level(Vector3 position) => new(position, 0f, 0f);
}
