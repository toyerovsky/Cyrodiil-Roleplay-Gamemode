using CyrodiilRP.Server.Ground;

namespace CyrodiilRP.Tests.Ground;

public sealed class GroundClearingRulesTests
{
    // A ref id of the game's own world (a sword lying in a dungeon) and one the server handed out for a drop.
    private const uint GameFileRef = 0x0001A2B3;
    private const uint ServerMadeRef = uint.MaxValue;

    private static readonly TimeSpan Hour = TimeSpan.FromMinutes(60);

    [Fact]
    public void A_round_warns_at_each_lead_then_clears_at_its_end()
    {
        var round = GroundClearingRules.RoundOf(Hour, [60, 10]);

        Assert.Equal(
        [
            new GroundClearingStep(Hour - TimeSpan.FromSeconds(60), GroundClearingStepKind.Warn, 60),
            new GroundClearingStep(Hour - TimeSpan.FromSeconds(10), GroundClearingStepKind.Warn, 10),
            new GroundClearingStep(Hour, GroundClearingStepKind.Clear, 0),
        ], round);
    }

    [Fact]
    public void The_longest_warning_comes_first_whatever_order_the_config_lists_them()
        => Assert.Equal(GroundClearingRules.RoundOf(Hour, [60, 10]), GroundClearingRules.RoundOf(Hour, [10, 60]));

    [Fact]
    public void A_round_without_warnings_only_clears_at_its_end()
        => Assert.Equal([new GroundClearingStep(Hour, GroundClearingStepKind.Clear, 0)], GroundClearingRules.RoundOf(Hour, []));

    [Fact]
    public void Only_an_item_a_player_dropped_is_cleared()
    {
        Assert.True(GroundClearingRules.IsLeftByPlayer(ServerMadeRef, seededCount: 0, isPersistent: false));

        Assert.False(GroundClearingRules.IsLeftByPlayer(GameFileRef, seededCount: 0, isPersistent: false));
        Assert.False(GroundClearingRules.IsLeftByPlayer(GameFileRef, seededCount: 1, isPersistent: false));
        Assert.False(GroundClearingRules.IsLeftByPlayer(GameFileRef, seededCount: 0, isPersistent: true));
        Assert.False(GroundClearingRules.IsLeftByPlayer(ServerMadeRef, seededCount: 3, isPersistent: false));
        Assert.False(GroundClearingRules.IsLeftByPlayer(ServerMadeRef, seededCount: 0, isPersistent: true));
    }
}
