using CyrodiilRP.Server;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneRespawnTimersTests
{
    private const uint Wolves = 0x0001A2B3;
    private const uint Imps = 0x0001A2B4;

    [Fact]
    public void A_spawner_is_due_once_its_dead_have_lain_the_set_time()
    {
        var timers = new ZoneRespawnTimers();
        Assert.Empty(timers.FindDue(new HashSet<uint> { Wolves }, 1_000, 240));
        Assert.Empty(timers.FindDue(new HashSet<uint> { Wolves }, 240_999, 240));
        Assert.Equal([Wolves], timers.FindDue(new HashSet<uint> { Wolves }, 241_000, 240));
    }

    [Fact]
    public void A_spawner_whose_dead_are_out_of_sight_or_that_lives_again_starts_over()
    {
        var timers = new ZoneRespawnTimers();
        timers.FindDue(new HashSet<uint> { Wolves, Imps }, 0, 240);
        Assert.Empty(timers.FindDue(new HashSet<uint> { Imps }, 100_000, 240));
        Assert.Equal([Imps], timers.FindDue(new HashSet<uint> { Wolves, Imps }, 240_000, 240));
        Assert.Equal([Wolves, Imps], timers.FindDue(new HashSet<uint> { Wolves, Imps }, 480_000, 240).Order());
    }

    [Fact]
    public void A_spawner_set_to_roll_is_forgotten_and_the_time_is_a_setting()
    {
        var timers = new ZoneRespawnTimers();
        timers.FindDue(new HashSet<uint> { Wolves }, 0, 240);
        timers.Forget(Wolves);
        Assert.Equal(0, timers.Count);
        Assert.Equal(240, new ZoneSettings().RespawnSeconds);
        Assert.Throws<InvalidOperationException>(() => new ZoneSettings { RespawnSeconds = -1 }.RequireValid());
    }
}
