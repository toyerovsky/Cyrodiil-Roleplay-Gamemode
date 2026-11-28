namespace CyrodiilRP.Common.Fishing;

// What an angler's upper body does: a pose that loops, or a move played once before the next pose.
public enum AnglerPose
{
    // The rod held out over the water, looped.
    Holding,

    // The rod drawn back while the cast is charged, looped.
    WindingUp,

    // The swing that throws the float, then Holding.
    Casting,

    // The throw from the wind-up, then Holding.
    CastingWound,

    // The tug at the bait, then Holding.
    Twitching,

    // The jerk that sets the hook, then Fighting.
    Striking,

    // The rod braced against the fish, looped.
    Fighting,

    // The catch held up and looked at, then Holding.
    Showing,
}
