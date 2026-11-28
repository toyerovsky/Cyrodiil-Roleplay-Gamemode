namespace CyrodiilRP.Common.Fishing;

// Which animation an angler plays for a pose, from which set, and for how long. Seconds.
public static class AnglerPoses
{
    public const int LeanLeft = -1;
    public const int LeanNone = 0;
    public const int LeanRight = 1;

    // A pose that loops is played again this long before it ends, or after the retry when it did not play.
    public const float PoseOverlap = 0.2f;
    public const float PoseRetrySeconds = 1f;
    public const float PoseShortest = 0.1f;
    // The mode's reel turns every half second: its loop is played again a whole turn before its end.
    public const float ReelOverlap = 0.5f;
    // A move not played by then (the character not drawn here) is left out.
    public const float StalePoseSeconds = 1f;

    // The float leaves the rod this far into the swing, and this far into the mode's throw from the wind-up.
    public const float ReleaseSeconds = 0.65f;
    public const float WoundReleaseSeconds = 0.18f;
    // A wind-up held shorter than this is thrown with the whole swing.
    public const float WoundUpAfter = 0.3f;

    // The game's look at the hand is played at this rate to run the whole show. An angler with no animation playing
    // stands with the arms spread.
    public const float GameShowLookSeconds = 3.2f;
    public const float GameShowRate = 0.5f;
    public const float ShowSeconds = GameShowLookSeconds / GameShowRate - PoseOverlap;

    private const string Own = "/Game/CyrodiilRP/Fishing/";
    private const string Humanoid = "/Game/Art/Animation/Humanoid/ThirdPerson/";
    private const string StaffIdle = Humanoid + "Staff/Locomotion/Normal/A_Humanoid_Staff_Idle.A_Humanoid_Staff_Idle";
    private const string StaffAttack = Humanoid + "Staff/Combat/Attacks/A_Humanoid_Staff_Attack_Right.A_Humanoid_Staff_Attack_Right";
    private const string StaffBlockHit = Humanoid + "Staff/Combat/Block/A_Humanoid_Staff_Block_Hit.A_Humanoid_Staff_Block_Hit";
    private const string StaffBlockIdle = Humanoid + "Staff/Combat/Block/A_Humanoid_Staff_Block_Idle.A_Humanoid_Staff_Block_Idle";
    private const string LookAtHand = Humanoid + "IdleAnims/A_Humanoid_OneHand_LookAt_Weapon.A_Humanoid_OneHand_LookAt_Weapon";

    // In a fight the lean wins over the reel: the rod's tip goes the way the angler leans.
    public static AnglerClip ClipOf(AnglerPose pose, int lean, bool reeling) => pose switch
    {
        AnglerPose.Holding => AnglerClip.Hold,
        AnglerPose.WindingUp => AnglerClip.WindUp,
        AnglerPose.Casting => AnglerClip.Cast,
        AnglerPose.CastingWound => AnglerClip.WindUpCast,
        AnglerPose.Twitching => AnglerClip.Twitch,
        AnglerPose.Striking => AnglerClip.Strike,
        AnglerPose.Showing => AnglerClip.Show,
        AnglerPose.Fighting => lean switch
        {
            LeanLeft => AnglerClip.FightLeft,
            LeanRight => AnglerClip.FightRight,
            LeanNone => reeling ? AnglerClip.Reel : AnglerClip.Fight,
            _ => throw new ArgumentOutOfRangeException(nameof(lean), lean, "A rod leans -1, 0 or 1."),
        },
    };

    // The game has no pose of its own for a wind-up, a twitch, a lean or the reel: its nearest stands in.
    public static string PathOf(AnglerAnimationSet set, AnglerClip clip) => set switch
    {
        AnglerAnimationSet.Mode => OwnPath(clip switch
        {
            AnglerClip.Hold => "A_Fishing_Hold",
            AnglerClip.WindUp => "A_Fishing_Windup",
            AnglerClip.Cast => "A_Fishing_Cast",
            AnglerClip.WindUpCast => "A_Fishing_Windup_Cast",
            AnglerClip.Twitch => "A_Fishing_Twitch",
            AnglerClip.Strike => "A_Fishing_Strike",
            AnglerClip.Fight => "A_Fishing_Fight",
            AnglerClip.FightLeft => "A_Fishing_Fight_Left",
            AnglerClip.FightRight => "A_Fishing_Fight_Right",
            AnglerClip.Reel => "A_Fishing_Reel",
            AnglerClip.Show => "A_Fishing_Show",
        }),
        AnglerAnimationSet.Game => clip switch
        {
            AnglerClip.Hold or AnglerClip.WindUp or AnglerClip.Twitch => StaffIdle,
            AnglerClip.Cast or AnglerClip.WindUpCast => StaffAttack,
            AnglerClip.Strike => StaffBlockHit,
            AnglerClip.Fight or AnglerClip.FightLeft or AnglerClip.FightRight or AnglerClip.Reel => StaffBlockIdle,
            AnglerClip.Show => LookAtHand,
        },
    };

    public static float RateOf(AnglerAnimationSet set, AnglerClip clip) =>
        set == AnglerAnimationSet.Game && clip == AnglerClip.Show ? GameShowRate : 1f;

    // The mode's show loops for as long as the catch is held up, the game's look is played once.
    public static bool IsOnce(AnglerAnimationSet set, AnglerPose pose) => pose switch
    {
        AnglerPose.Casting or AnglerPose.CastingWound or AnglerPose.Twitching or AnglerPose.Striking => true,
        AnglerPose.Showing => set == AnglerAnimationSet.Game,
        AnglerPose.Holding or AnglerPose.WindingUp or AnglerPose.Fighting => false,
    };

    public static AnglerPose After(AnglerPose pose) => pose switch
    {
        AnglerPose.Holding or AnglerPose.Casting or AnglerPose.CastingWound or AnglerPose.Twitching or AnglerPose.Showing => AnglerPose.Holding,
        AnglerPose.WindingUp => AnglerPose.WindingUp,
        AnglerPose.Striking or AnglerPose.Fighting => AnglerPose.Fighting,
    };

    // The next play takes over before this one ends, and the catch is held up no longer than the show.
    public static float ReplaysAfter(AnglerAnimationSet set, AnglerClip clip, float played)
    {
        var overlap = set == AnglerAnimationSet.Mode && clip == AnglerClip.Reel ? ReelOverlap : PoseOverlap;
        var lasts = Math.Max(played - overlap, PoseShortest);
        return clip == AnglerClip.Show ? Math.Min(lasts, ShowSeconds) : lasts;
    }

    public static float WaitAfterFailing(AnglerPose pose) => pose switch
    {
        AnglerPose.Holding or AnglerPose.WindingUp or AnglerPose.Fighting => PoseRetrySeconds,
        AnglerPose.Casting or AnglerPose.CastingWound or AnglerPose.Twitching or AnglerPose.Striking => 0f,
        AnglerPose.Showing => ShowSeconds,
    };

    // The rod is drawn back from a hold or the end of a throw, and held out again when the charge is let go.
    public static AnglerPose WindUp(AnglerPose pose, bool woundUp) => pose switch
    {
        AnglerPose.Holding or AnglerPose.Casting or AnglerPose.CastingWound or AnglerPose.Twitching => woundUp ? AnglerPose.WindingUp : pose,
        AnglerPose.WindingUp => woundUp ? pose : AnglerPose.Holding,
        AnglerPose.Striking or AnglerPose.Fighting or AnglerPose.Showing => pose,
    };

    // The throw from a wind-up held for so long, or the whole swing.
    public static AnglerPose CastFrom(AnglerPose pose, float heldSeconds) =>
        pose == AnglerPose.WindingUp && heldSeconds >= WoundUpAfter ? AnglerPose.CastingWound : AnglerPose.Casting;

    public static float ReleaseSecondsOf(AnglerAnimationSet set, AnglerPose cast) =>
        set == AnglerAnimationSet.Mode && cast == AnglerPose.CastingWound ? WoundReleaseSeconds : ReleaseSeconds;

    // The tug at the bait is the mode's own: with the game's set the angler keeps the hold.
    public static AnglerPose Twitch(AnglerAnimationSet set, AnglerPose pose) => pose switch
    {
        AnglerPose.Holding or AnglerPose.Casting or AnglerPose.CastingWound or AnglerPose.Twitching =>
            set == AnglerAnimationSet.Mode ? AnglerPose.Twitching : pose,
        AnglerPose.WindingUp or AnglerPose.Striking or AnglerPose.Fighting or AnglerPose.Showing => pose,
    };

    private static string OwnPath(string name) => $"{Own}{name}.{name}";
}
