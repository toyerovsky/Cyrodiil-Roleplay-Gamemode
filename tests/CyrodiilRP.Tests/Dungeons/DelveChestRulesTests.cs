using System.Numerics;
using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Dungeons;

namespace CyrodiilRP.Tests.Dungeons;

public sealed class DelveChestRulesTests
{
    private static readonly Vector3 Stood = new(1000f, 2000f, 500f);

    [Fact]
    public void The_chest_drops_on_a_corpse_that_lies_where_the_creature_fell()
    {
        var corpse = Stood + new Vector3(120f, -80f, -40f);

        Assert.Equal(corpse, DelveChestRules.SpotOf(Stood, corpse));
    }

    [Fact]
    public void A_corpse_thrown_far_has_the_chest_back_where_the_creature_stood()
    {
        var corpse = Stood + new Vector3(DelveChestRules.MostCorpseDrift + 1f, 0f, 0f);

        Assert.Equal(Stood, DelveChestRules.SpotOf(Stood, corpse));
    }

    [Fact]
    public void A_corpse_fallen_into_a_crack_or_lava_has_the_chest_back_where_the_creature_stood()
    {
        var corpse = Stood - new Vector3(0f, 0f, DelveChestRules.MostCorpseFall + 1f);

        Assert.Equal(Stood, DelveChestRules.SpotOf(Stood, corpse));
    }

    [Fact]
    public void A_creature_gone_has_the_chest_where_it_stood() =>
        Assert.Equal(Stood, DelveChestRules.SpotOf(Stood, null));

    [Fact]
    public void The_last_kill_is_the_creature_alive_before_and_not_now()
    {
        var before = new Dictionary<uint, Vector3> { [1] = new(0f, 0f, 0f), [2] = Stood };

        Assert.Equal(new DelveKill(2, Stood), DelveChestRules.LastKill(before, new HashSet<uint> { 1 }, []));
    }

    [Fact]
    public void Of_two_last_kills_at_once_the_one_that_stood_nearest_a_character_wins()
    {
        var near = new Vector3(5000f, 0f, 0f);
        var before = new Dictionary<uint, Vector3> { [1] = new(0f, 0f, 0f), [2] = near };

        Assert.Equal(new DelveKill(2, near), DelveChestRules.LastKill(before, new HashSet<uint>(), [new Vector3(5100f, 0f, 0f)]));
    }

    [Fact]
    public void With_nobody_to_measure_from_the_lowest_ref_id_wins()
    {
        var before = new Dictionary<uint, Vector3> { [9] = Stood, [3] = new(0f, 0f, 0f) };

        Assert.Equal(3u, DelveChestRules.LastKill(before, new HashSet<uint>(), [])?.RefId);
    }

    [Fact]
    public void No_creature_gone_since_the_last_look_is_no_last_kill()
    {
        var before = new Dictionary<uint, Vector3> { [1] = Stood };

        Assert.Null(DelveChestRules.LastKill(before, new HashSet<uint> { 1 }, []));
        Assert.Null(DelveChestRules.LastKill(new Dictionary<uint, Vector3>(), new HashSet<uint>(), []));
    }

    [Fact]
    public void A_corpse_still_falling_off_a_ledge_is_not_yet_where_it_lies()
    {
        Assert.False(DelveChestRules.IsStill(Stood, Stood - new Vector3(0f, 0f, 250f)));
        Assert.True(DelveChestRules.IsStill(Stood, Stood + new Vector3(DelveChestRules.MostStillMove, 0f, 0f)));
    }

    [Fact]
    public void A_rest_straight_under_the_spot_within_the_drop_is_taken()
    {
        Assert.True(DelveChestRules.IsRestOf(Stood, Level(Stood - new Vector3(0f, 0f, 90f))));
        Assert.True(DelveChestRules.IsRestOf(Stood, Level(Stood + new Vector3(DelveChestRules.MostRestDrift, 0f, 0f))));
    }

    [Fact]
    public void A_rest_off_to_the_side_above_the_lift_or_below_the_drop_is_refused()
    {
        var bottom = Stood.Z + DelveChestRules.RestLift - DelveChestRules.RestDrop;

        Assert.False(DelveChestRules.IsRestOf(Stood, Level(Stood + new Vector3(DelveChestRules.MostRestDrift + 1f, 0f, 0f))));
        Assert.False(DelveChestRules.IsRestOf(Stood, Level(Stood + new Vector3(0f, 0f, DelveChestRules.RestLift + 1f))));
        Assert.False(DelveChestRules.IsRestOf(Stood, Level(Stood with { Z = bottom - 1f })));
        Assert.False(DelveChestRules.IsRestOf(Stood, Level(Stood with { Z = float.NaN })));
    }

    [Fact]
    public void A_rest_on_ground_that_leans_up_to_the_most_is_taken_tilted()
    {
        var under = Stood - new Vector3(0f, 0f, 90f);

        Assert.True(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, DelveChestRules.MostTilt, -DelveChestRules.MostTilt)));
        Assert.True(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, -12f, 7f)));
    }

    [Fact]
    public void A_rest_on_ground_that_leans_more_or_with_no_tilt_to_read_is_refused()
    {
        var under = Stood - new Vector3(0f, 0f, 90f);

        Assert.False(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, DelveChestRules.MostTilt + 1f, 0f)));
        Assert.False(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, 0f, -DelveChestRules.MostTilt - 1f)));
        Assert.False(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, float.NaN, 0f)));
        Assert.False(DelveChestRules.IsRestOf(Stood, new DelveChestRest(under, 0f, float.PositiveInfinity)));
    }

    [Fact]
    public void Without_a_rest_the_chest_stands_at_the_feet_of_the_spot() =>
        Assert.Equal(Level(Stood with { Z = Stood.Z - DelveChestRules.FeetBelowPosition }), DelveChestRules.FallbackRest(Stood));

    [Fact]
    public void A_run_is_cleared_once_its_creatures_were_seen_and_none_is_alive()
    {
        Assert.False(DelveChestRules.IsCleared(sawCreatures: true, alive: 2, sinceSetUpMs: 600_000, waitMs: 120_000));
        Assert.True(DelveChestRules.IsCleared(sawCreatures: true, alive: 0, sinceSetUpMs: 5_000, waitMs: 120_000));
    }

    [Fact]
    public void A_run_whose_creatures_never_showed_is_cleared_only_after_the_wait()
    {
        Assert.False(DelveChestRules.IsCleared(sawCreatures: false, alive: 0, sinceSetUpMs: 119_999, waitMs: 120_000));
        Assert.True(DelveChestRules.IsCleared(sawCreatures: false, alive: 0, sinceSetUpMs: 120_000, waitMs: 120_000));
    }

    [Theory]
    [InlineData("Fighting", 0, "Waiting")]
    [InlineData("Fighting", 7, "Slain")]
    [InlineData("Settling", 7, "Slain")]
    [InlineData("Placing", 7, "Slain")]
    [InlineData("Open", 0, "Open")]
    [InlineData("Open", 7, "Open")]
    public void The_progress_counts_the_creatures_until_the_chest_stands(string state, int creatures, string banner) =>
        Assert.Equal(Enum.Parse<DelveBanner>(banner), DelveChestRules.BannerOf(Enum.Parse<DelveChestState>(state), creatures));

    [Theory]
    [InlineData("Waiting")]
    [InlineData("None")]
    public void A_run_not_yet_set_up_or_without_a_chest_has_no_progress(string state) =>
        Assert.Throws<InvalidOperationException>(() => DelveChestRules.BannerOf(Enum.Parse<DelveChestState>(state), 3));

    private static DelveChestRest Level(Vector3 position) => DelveChestRest.Level(position);
}
