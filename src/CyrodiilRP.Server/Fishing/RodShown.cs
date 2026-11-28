namespace CyrodiilRP.Server.Fishing;

// What the games near an angler were last told of the rod: how far it bends, 0 straight to FishFightRules.MostBend,
// whether the angler turns the reel, the way the rod leans (-1 left, 0, 1 right) and whether it is drawn back for a cast.
internal readonly record struct RodShown(int Bend, bool Reels, int Lean, bool WoundUp)
{
    public static readonly RodShown AtRest = new(Bend: 0, Reels: false, Lean: 0, WoundUp: false);

    // The bend by the line's tension in a fight, a little at the bite, straight otherwise. The reel and the lean count
    // in a fight only, the wind-up before a cast only.
    public static RodShown Of(FishingLine line, int bendBefore)
    {
        var fights = line.Stage == FishingStage.Fight;
        var bend = line.Stage switch
        {
            FishingStage.Fight => FishFightRules.BendOf(line.Tension, bendBefore),
            FishingStage.Bite => FishFightRules.BiteBend,
            FishingStage.Aim or FishingStage.Waiting or FishingStage.Rest => 0,
        };
        return new RodShown(bend, fights && line.Reeling, fights ? line.Lean : 0, line.IsWoundUp);
    }
}
