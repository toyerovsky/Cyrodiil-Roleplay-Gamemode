using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PlotReachTests
{
    // Tiles 10 to 14 each way, so its edges stand at 10 and 14 tiles
    private static readonly PlotBox Plot = new(10, 10, 4, 4, 0f, 1500f);
    private const float Reach = 60_000f;

    [Fact]
    public void A_plot_is_measured_from_its_nearest_edge_and_inside_it_is_no_way_off()
    {
        Assert.Equal(0f, PlotReach.DistanceTo(Plot, Plot.Center));
        Assert.Equal(1000f, PlotReach.DistanceTo(Plot, new Vector3(Plot.MaxX + 1000f, Plot.Center.Y, 0f)), 0.01f);
        Assert.Equal(500f, PlotReach.DistanceTo(Plot, new Vector3(Plot.MinX - 300f, Plot.MinY - 400f, 9000f)), 0.01f);
    }

    [Fact]
    public void A_plot_told_stays_a_tenth_past_the_reach_and_a_new_one_comes_only_within_it()
    {
        var past = new Vector3(Plot.MaxX + Reach * 1.05f, Plot.Center.Y, 0f);

        Assert.False(PlotReach.IsNear(Plot, past, Reach, told: false));
        Assert.True(PlotReach.IsNear(Plot, past, Reach, told: true));
        Assert.False(PlotReach.IsNear(Plot, past with { X = Plot.MaxX + Reach * 1.2f }, Reach, told: true));
        Assert.True(PlotReach.IsNear(Plot, past with { X = Plot.MaxX + Reach }, Reach, told: false));
    }
}
