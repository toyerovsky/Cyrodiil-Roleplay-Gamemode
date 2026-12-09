using CyrodiilRP.Server;

namespace CyrodiilRP.Tests.Ground;

public sealed class GroundSettingsTests
{
    [Fact]
    public void The_shipped_defaults_are_valid() => new GroundSettings().RequireValid();

    [Fact]
    public void Zero_minutes_never_clears_and_needs_no_valid_warnings() =>
        new GroundSettings { ClearEveryMinutes = 0, WarnSeconds = [0, 0] }.RequireValid();

    [Fact]
    public void Negative_minutes_stop_the_mod() =>
        Assert.Contains("clearEveryMinutes", Assert.Throws<InvalidOperationException>(
            () => new GroundSettings { ClearEveryMinutes = -1 }.RequireValid()).Message);

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(60)]
    [InlineData(61)]
    public void A_warning_must_come_within_the_round(int seconds) =>
        Assert.Contains("warnSeconds", Assert.Throws<InvalidOperationException>(
            () => new GroundSettings { ClearEveryMinutes = 1, WarnSeconds = [seconds] }.RequireValid()).Message);

    [Fact]
    public void The_same_warning_twice_stops_the_mod() =>
        Assert.Contains("warnSeconds", Assert.Throws<InvalidOperationException>(
            () => new GroundSettings { WarnSeconds = [10, 10] }.RequireValid()).Message);
}
