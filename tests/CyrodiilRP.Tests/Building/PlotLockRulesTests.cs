using System.Numerics;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PlotLockRulesTests
{
    [Fact]
    public void What_is_locked_lets_through_only_who_may_build_and_what_is_not_lets_anyone()
    {
        Assert.True(PlotLockRules.MayPass(locked: true, mayBuild: true, insideHome: false));
        Assert.False(PlotLockRules.MayPass(locked: true, mayBuild: false, insideHome: false));
        Assert.True(PlotLockRules.MayPass(locked: false, mayBuild: false, insideHome: false));
        Assert.True(PlotLockRules.MayPass(locked: false, mayBuild: true, insideHome: false));
        Assert.True(PlotLockRules.MayPass(locked: true, mayBuild: false, insideHome: true));
    }

    [Fact]
    public void The_nearest_within_reach_is_chosen_and_none_past_it()
    {
        var player = new Vector3(100f, 100f, 0f);
        var near = new Spot(new Vector3(150f, 100f, 0f));
        var nearer = new Spot(new Vector3(100f, 130f, 0f));
        var far = new Spot(new Vector3(100f + PlotLockRules.Reach + 1f, 100f, 0f));

        Assert.Same(nearer, PlotLockRules.Nearest([near, far, nearer], spot => spot.At, player));
        Assert.Null(PlotLockRules.Nearest([far], spot => spot.At, player));
    }

    private sealed record Spot(Vector3 At);
}
