using System.Numerics;
using CyrodiilRP.Common.Goodies;

namespace CyrodiilRP.Server.Dungeons;

internal static class DelveChestRules
{
    // A corpse is trusted as the chest's spot while it lies this close to where the creature last stood alive, and no
    // farther below it: one thrown farther, or fallen into a crack, a chasm or lava, has the chest at where it stood.
    public const float MostCorpseDrift = 300f;
    public const float MostCorpseFall = 150f;

    // The chest is dropped from this far over the spot, at most this far down, onto whatever its box first meets.
    public const float RestLift = 60f;
    public const float RestDrop = 400f;

    // A corpse that moved no more than this since the last look lies still.
    public const float MostStillMove = 10f;

    // A rest a player's game reports is taken this close to the spot across, and within the drop.
    public const float MostRestDrift = 50f;

    // Where the chest stands when no game finds its rest: a character's position is the middle of its capsule.
    public const float FeetBelowPosition = 90f;

    // Cleared once the run's creatures were seen and none is alive, or, if none ever showed, after the wait.
    public static bool IsCleared(bool sawCreatures, int alive, long sinceSetUpMs, int waitMs) =>
        sawCreatures ? alive == 0 : sinceSetUpMs >= waitMs;

    // Where the chest drops for a creature that died: its corpse, or where it last stood alive when the corpse lies too
    // far from there or too far below it. corpse: null when the creature is gone.
    public static Vector3 SpotOf(Vector3 stood, Vector3? corpse) =>
        corpse is { } body && Vector3.Distance(body, stood) <= MostCorpseDrift && body.Z >= stood.Z - MostCorpseFall ? body : stood;

    // The last kill: of the creatures alive at the last look and not now, the one that stood nearest a character of the
    // run (the lowest ref id with none to measure from). Null when none of them is gone.
    public static DelveKill? LastKill(IReadOnlyDictionary<uint, Vector3> aliveBefore, IReadOnlySet<uint> aliveNow,
        IReadOnlyList<Vector3> characters)
    {
        var kills = aliveBefore
            .Where(creature => !aliveNow.Contains(creature.Key))
            .OrderBy(creature => creature.Key)
            .Select(creature => new DelveKill(creature.Key, creature.Value))
            .ToList();
        if (kills.Count == 0)
            return null;

        return characters.Count == 0
            ? kills[0]
            : kills.MinBy(kill => characters.Min(character => Vector3.DistanceSquared(kill.Stood, character)));
    }

    // A falling or sliding corpse is not yet where it comes to lie.
    public static bool IsStill(Vector3 before, Vector3 now) => Vector3.Distance(before, now) <= MostStillMove;

    // Whether a rest a player's game reported belongs to the spot asked about: straight under it, within the drop.
    public static bool IsRestOf(Vector3 spot, Vector3 rest)
    {
        var across = new Vector2(rest.X - spot.X, rest.Y - spot.Y).Length();
        return float.IsFinite(rest.X) && float.IsFinite(rest.Y) && float.IsFinite(rest.Z)
               && across <= MostRestDrift && rest.Z <= spot.Z + RestLift && rest.Z >= spot.Z + RestLift - RestDrop;
    }

    // Where the chest stands when no game found its rest: at the feet of a character of the spot's height.
    public static Vector3 FallbackRest(Vector3 spot) => spot with { Z = spot.Z - FeetBelowPosition };

    // The progress shown while the run fights, then once the chest stands.
    public static DelveBanner BannerOf(DelveChestState state, int creatures) => state switch
    {
        DelveChestState.Open => DelveBanner.Open,
        DelveChestState.Fighting or DelveChestState.Settling or DelveChestState.Placing => creatures == 0 ? DelveBanner.Waiting : DelveBanner.Slain,
        DelveChestState.Waiting or DelveChestState.None =>
            throw new InvalidOperationException($"A delve chest {state} has no progress: only a run that fights or has its chest shows it."),
    };
}
