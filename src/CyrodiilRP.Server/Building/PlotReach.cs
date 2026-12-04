using System.Numerics;
using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Server.Building;

// Which plots a player's game stands the pieces of: those within reach of the character's ground position, measured to
// the plot's nearest edge. A plot already told stays a tenth farther, so one walking along the edge of the reach is not
// sent its pieces again and again.
internal static class PlotReach
{
    private const float KeptShare = 1.1f;

    public static bool IsNear(PlotBox box, Vector3 position, float reach, bool told) =>
        DistanceTo(box, position) <= (told ? reach * KeptShare : reach);

    // None inside the plot.
    public static float DistanceTo(PlotBox box, Vector3 point)
    {
        var x = MathF.Max(MathF.Max(box.MinX - point.X, 0f), point.X - box.MaxX);
        var y = MathF.Max(MathF.Max(box.MinY - point.Y, 0f), point.Y - box.MaxY);
        return MathF.Sqrt(x * x + y * y);
    }
}
