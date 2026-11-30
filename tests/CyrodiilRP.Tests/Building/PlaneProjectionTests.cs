using System.Numerics;
using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PlaneProjectionTests
{
    private const float Focal = 0.9f;
    private const float Aspect = 16f / 9f;
    private const int Points = 48;

    // A camera at the origin looking along +X, Y to the right and Z up, as shares of a 16:9 screen.
    private static bool TryProject(Vector3 point, out Vector2 screen)
    {
        screen = default;
        if (point.X <= 0f)
            return false;

        screen = new Vector2(0.5f + point.Y / point.X * Focal, 0.5f - point.Z / point.X * Focal * Aspect);
        return true;
    }

    [Theory]
    [InlineData(0f, 0f, 1f)]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0.6f, -0.3f, 0.74f)]
    public void Four_projected_points_place_every_point_of_a_ring_as_the_camera_would(float axisX, float axisY, float axisZ)
    {
        var middle = new Vector3(800f, 120f, -90f);
        var axis = Vector3.Normalize(new Vector3(axisX, axisY, axisZ));
        var along = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX)) * 150f;
        var across = Vector3.Cross(axis, along);

        Assert.True(TryProject(middle + along, out var east));
        Assert.True(TryProject(middle - along, out var west));
        Assert.True(TryProject(middle + across, out var north));
        Assert.True(TryProject(middle - across, out var south));
        Assert.True(PlaneProjection.TryFit(east, west, north, south, out var plane));

        for (var point = 0; point < Points; point++)
        {
            var angle = point * 2f * MathF.PI / Points;
            Assert.True(TryProject(middle + along * MathF.Cos(angle) + across * MathF.Sin(angle), out var expected));
            Assert.True(plane.TryMap(MathF.Cos(angle), MathF.Sin(angle), out var mapped));
            Assert.InRange(Vector2.Distance(expected, mapped), 0f, 1e-4f);
        }
    }

    [Fact]
    public void Points_on_one_line_fit_no_flat()
    {
        Assert.False(PlaneProjection.TryFit(new Vector2(0.6f, 0.5f), new Vector2(0.4f, 0.5f), new Vector2(0.7f, 0.5f), new Vector2(0.3f, 0.5f), out _));
    }
}
