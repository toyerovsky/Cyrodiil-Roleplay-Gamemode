using System.Numerics;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneTwinsTests
{
    [Theory]
    [InlineData(0u)]
    [InlineData(0x0001A2B3u)]
    [InlineData(uint.MaxValue)]
    public void A_twin_stands_a_few_steps_off_on_the_same_height(uint spawner)
    {
        var at = new Vector3(1000f, -2000f, 300f);
        var beside = ZoneTwins.Beside(at, spawner);
        Assert.Equal(ZoneTwins.Distance, Vector3.Distance(at, beside), 2);
        Assert.Equal(at.Z, beside.Z);
        Assert.Equal(beside, ZoneTwins.Beside(at, spawner));
    }

    [Fact]
    public void A_twin_faces_another_way_and_twins_are_on_unless_turned_off()
    {
        Assert.NotEqual(90f, ZoneTwins.Facing(90f));
        Assert.InRange(ZoneTwins.Facing(350f), 0f, 360f);
        Assert.True(new ZoneSettings().Twins);
    }
}
