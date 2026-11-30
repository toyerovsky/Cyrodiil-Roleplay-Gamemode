using System.Numerics;

namespace CyrodiilRP.Client.Building;

// A box on the screen, from one corner to the other, in shares of the screen from its top left.
internal readonly record struct ScreenBox(Vector2 From, Vector2 To)
{
    public bool Holds(Vector2 point) =>
        point.X >= MathF.Min(From.X, To.X) && point.X <= MathF.Max(From.X, To.X) && point.Y >= MathF.Min(From.Y, To.Y) && point.Y <= MathF.Max(From.Y, To.Y);
}
