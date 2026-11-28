using CyrodiilRP.Common.Fishing;

namespace CyrodiilRP.Tests.FishingClient;

public sealed class AnglerPosesTests
{
    [Theory]
    [InlineData(AnglerPoses.LeanLeft, false, AnglerClip.FightLeft)]
    [InlineData(AnglerPoses.LeanLeft, true, AnglerClip.FightLeft)]
    [InlineData(AnglerPoses.LeanRight, false, AnglerClip.FightRight)]
    [InlineData(AnglerPoses.LeanRight, true, AnglerClip.FightRight)]
    [InlineData(AnglerPoses.LeanNone, true, AnglerClip.Reel)]
    [InlineData(AnglerPoses.LeanNone, false, AnglerClip.Fight)]
    public void In_a_fight_the_rod_goes_the_way_the_angler_leans_and_the_lean_wins_over_the_reel(int lean, bool reeling, AnglerClip clip) =>
        Assert.Equal(clip, AnglerPoses.ClipOf(AnglerPose.Fighting, lean, reeling));

    [Fact]
    public void A_lean_that_is_none_of_the_three_is_refused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => AnglerPoses.ClipOf(AnglerPose.Fighting, lean: 2, reeling: false));

    [Theory]
    [InlineData(AnglerPose.Holding, AnglerClip.Hold)]
    [InlineData(AnglerPose.WindingUp, AnglerClip.WindUp)]
    [InlineData(AnglerPose.Casting, AnglerClip.Cast)]
    [InlineData(AnglerPose.CastingWound, AnglerClip.WindUpCast)]
    [InlineData(AnglerPose.Twitching, AnglerClip.Twitch)]
    [InlineData(AnglerPose.Striking, AnglerClip.Strike)]
    [InlineData(AnglerPose.Showing, AnglerClip.Show)]
    public void Outside_a_fight_the_lean_and_the_reel_change_nothing(AnglerPose pose, AnglerClip clip)
    {
        Assert.Equal(clip, AnglerPoses.ClipOf(pose, AnglerPoses.LeanNone, reeling: false));
        Assert.Equal(clip, AnglerPoses.ClipOf(pose, AnglerPoses.LeanLeft, reeling: true));
    }

    [Fact]
    public void The_mode_has_an_animation_of_its_own_for_every_clip()
    {
        var paths = Enum.GetValues<AnglerClip>().Select(clip => AnglerPoses.PathOf(AnglerAnimationSet.Mode, clip)).ToList();

        Assert.Equal(paths.Count, paths.Distinct().Count());
        Assert.All(paths, path => Assert.StartsWith("/Game/CyrodiilRP/Fishing/A_Fishing_", path));
        Assert.Equal("/Game/CyrodiilRP/Fishing/A_Fishing_Windup_Cast.A_Fishing_Windup_Cast",
            AnglerPoses.PathOf(AnglerAnimationSet.Mode, AnglerClip.WindUpCast));
    }

    [Fact]
    public void The_game_plays_its_nearest_where_it_has_no_pose_of_its_own()
    {
        string Game(AnglerClip clip) => AnglerPoses.PathOf(AnglerAnimationSet.Game, clip);

        Assert.All(Enum.GetValues<AnglerClip>(), clip => Assert.StartsWith("/Game/Art/Animation/", Game(clip)));
        Assert.Equal(Game(AnglerClip.Hold), Game(AnglerClip.WindUp));
        Assert.Equal(Game(AnglerClip.Hold), Game(AnglerClip.Twitch));
        Assert.Equal(Game(AnglerClip.Cast), Game(AnglerClip.WindUpCast));
        Assert.Equal(Game(AnglerClip.Fight), Game(AnglerClip.FightLeft));
        Assert.Equal(Game(AnglerClip.Fight), Game(AnglerClip.FightRight));
        Assert.Equal(Game(AnglerClip.Fight), Game(AnglerClip.Reel));
    }

    [Fact]
    public void A_wind_up_held_long_enough_is_thrown_from_where_it_is_and_lets_the_float_go_sooner()
    {
        var wound = AnglerPoses.CastFrom(AnglerPose.WindingUp, AnglerPoses.WoundUpAfter);

        Assert.Equal(AnglerPose.CastingWound, wound);
        Assert.Equal(AnglerPose.Casting, AnglerPoses.CastFrom(AnglerPose.WindingUp, AnglerPoses.WoundUpAfter - 0.01f));
        Assert.Equal(AnglerPose.Casting, AnglerPoses.CastFrom(AnglerPose.Holding, heldSeconds: 10f));
        Assert.Equal(AnglerPoses.WoundReleaseSeconds, AnglerPoses.ReleaseSecondsOf(AnglerAnimationSet.Mode, wound));
        Assert.Equal(AnglerPoses.ReleaseSeconds, AnglerPoses.ReleaseSecondsOf(AnglerAnimationSet.Mode, AnglerPose.Casting));
        Assert.True(AnglerPoses.WoundReleaseSeconds < AnglerPoses.ReleaseSeconds);
    }

    [Fact]
    public void The_games_swing_lets_the_float_go_at_its_own_moment_whatever_the_cast()
    {
        Assert.Equal(AnglerPoses.ReleaseSeconds, AnglerPoses.ReleaseSecondsOf(AnglerAnimationSet.Game, AnglerPose.CastingWound));
        Assert.Equal(AnglerPoses.ReleaseSeconds, AnglerPoses.ReleaseSecondsOf(AnglerAnimationSet.Game, AnglerPose.Casting));
    }

    [Theory]
    [InlineData(AnglerPose.Holding, AnglerPose.WindingUp)]
    [InlineData(AnglerPose.Casting, AnglerPose.WindingUp)]
    [InlineData(AnglerPose.CastingWound, AnglerPose.WindingUp)]
    [InlineData(AnglerPose.Twitching, AnglerPose.WindingUp)]
    [InlineData(AnglerPose.WindingUp, AnglerPose.WindingUp)]
    [InlineData(AnglerPose.Striking, AnglerPose.Striking)]
    [InlineData(AnglerPose.Fighting, AnglerPose.Fighting)]
    [InlineData(AnglerPose.Showing, AnglerPose.Showing)]
    public void The_rod_is_drawn_back_only_from_a_hold_or_the_end_of_a_throw(AnglerPose from, AnglerPose woundUp) =>
        Assert.Equal(woundUp, AnglerPoses.WindUp(from, woundUp: true));

    [Fact]
    public void A_charge_let_go_holds_the_rod_out_again_and_changes_no_other_pose()
    {
        Assert.Equal(AnglerPose.Holding, AnglerPoses.WindUp(AnglerPose.WindingUp, woundUp: false));
        Assert.All(Enum.GetValues<AnglerPose>().Where(pose => pose != AnglerPose.WindingUp),
            pose => Assert.Equal(pose, AnglerPoses.WindUp(pose, woundUp: false)));
    }

    [Fact]
    public void A_twitch_is_played_with_the_modes_set_only_and_never_in_a_fight_or_a_show()
    {
        Assert.Equal(AnglerPose.Twitching, AnglerPoses.Twitch(AnglerAnimationSet.Mode, AnglerPose.Holding));
        Assert.Equal(AnglerPose.Twitching, AnglerPoses.Twitch(AnglerAnimationSet.Mode, AnglerPose.Twitching));
        Assert.Equal(AnglerPose.Holding, AnglerPoses.Twitch(AnglerAnimationSet.Game, AnglerPose.Holding));
        Assert.Equal(AnglerPose.Fighting, AnglerPoses.Twitch(AnglerAnimationSet.Mode, AnglerPose.Fighting));
        Assert.Equal(AnglerPose.Showing, AnglerPoses.Twitch(AnglerAnimationSet.Mode, AnglerPose.Showing));
    }

    [Fact]
    public void A_move_is_played_once_and_gives_way_to_the_pose_after_it()
    {
        foreach (var set in Enum.GetValues<AnglerAnimationSet>())
        {
            Assert.True(AnglerPoses.IsOnce(set, AnglerPose.Casting));
            Assert.True(AnglerPoses.IsOnce(set, AnglerPose.CastingWound));
            Assert.True(AnglerPoses.IsOnce(set, AnglerPose.Twitching));
            Assert.True(AnglerPoses.IsOnce(set, AnglerPose.Striking));
            Assert.False(AnglerPoses.IsOnce(set, AnglerPose.Holding));
            Assert.False(AnglerPoses.IsOnce(set, AnglerPose.WindingUp));
            Assert.False(AnglerPoses.IsOnce(set, AnglerPose.Fighting));
        }

        Assert.Equal(AnglerPose.Holding, AnglerPoses.After(AnglerPose.Casting));
        Assert.Equal(AnglerPose.Holding, AnglerPoses.After(AnglerPose.CastingWound));
        Assert.Equal(AnglerPose.Holding, AnglerPoses.After(AnglerPose.Twitching));
        Assert.Equal(AnglerPose.Fighting, AnglerPoses.After(AnglerPose.Striking));
    }

    [Fact]
    public void A_loop_is_followed_by_itself_and_a_show_by_the_hold()
    {
        Assert.Equal(AnglerPose.Holding, AnglerPoses.After(AnglerPose.Holding));
        Assert.Equal(AnglerPose.WindingUp, AnglerPoses.After(AnglerPose.WindingUp));
        Assert.Equal(AnglerPose.Fighting, AnglerPoses.After(AnglerPose.Fighting));
        Assert.Equal(AnglerPose.Holding, AnglerPoses.After(AnglerPose.Showing));
    }

    [Fact]
    public void A_loop_that_did_not_play_is_tried_again_and_a_move_that_did_not_gives_way_at_once()
    {
        foreach (var loop in new[] { AnglerPose.Holding, AnglerPose.WindingUp, AnglerPose.Fighting })
            Assert.Equal(AnglerPoses.PoseRetrySeconds, AnglerPoses.WaitAfterFailing(loop));
        foreach (var move in new[] { AnglerPose.Casting, AnglerPose.CastingWound, AnglerPose.Twitching, AnglerPose.Striking })
            Assert.Equal(0f, AnglerPoses.WaitAfterFailing(move));
        Assert.Equal(AnglerPoses.ShowSeconds, AnglerPoses.WaitAfterFailing(AnglerPose.Showing));
    }

    [Fact]
    public void The_modes_show_loops_at_its_own_speed_and_the_games_look_is_played_once_slowed()
    {
        Assert.False(AnglerPoses.IsOnce(AnglerAnimationSet.Mode, AnglerPose.Showing));
        Assert.True(AnglerPoses.IsOnce(AnglerAnimationSet.Game, AnglerPose.Showing));
        Assert.Equal(1f, AnglerPoses.RateOf(AnglerAnimationSet.Mode, AnglerClip.Show));
        Assert.Equal(AnglerPoses.GameShowRate, AnglerPoses.RateOf(AnglerAnimationSet.Game, AnglerClip.Show));
        Assert.All(Enum.GetValues<AnglerClip>().Where(clip => clip != AnglerClip.Show),
            clip => Assert.Equal(1f, AnglerPoses.RateOf(AnglerAnimationSet.Game, clip)));
    }

    [Fact]
    public void A_loop_is_played_again_before_it_ends_and_the_modes_reel_a_whole_turn_before()
    {
        const float played = 3f;

        Assert.Equal(played - AnglerPoses.ReelOverlap, AnglerPoses.ReplaysAfter(AnglerAnimationSet.Mode, AnglerClip.Reel, played));
        Assert.Equal(played - AnglerPoses.PoseOverlap, AnglerPoses.ReplaysAfter(AnglerAnimationSet.Game, AnglerClip.Reel, played));
        Assert.Equal(played - AnglerPoses.PoseOverlap, AnglerPoses.ReplaysAfter(AnglerAnimationSet.Mode, AnglerClip.Fight, played));
        Assert.Equal(AnglerPoses.PoseShortest, AnglerPoses.ReplaysAfter(AnglerAnimationSet.Mode, AnglerClip.Twitch, played: 0.05f));
        Assert.Equal(AnglerPoses.ShowSeconds, AnglerPoses.ReplaysAfter(AnglerAnimationSet.Game, AnglerClip.Show, played: 60f));
    }
}
