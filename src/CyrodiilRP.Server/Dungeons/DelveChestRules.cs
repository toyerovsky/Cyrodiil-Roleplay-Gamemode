using System.Numerics;
using CyrodiilRP.Common.Goodies;

namespace CyrodiilRP.Server.Dungeons;

internal static class DelveChestRules
{
    // A corpse is trusted as the chest's spot while it lies this close to where the creature last stood alive, and no
    // farther below it: one thrown farther, or fallen into a crack, a chasm or lava, has the chest at where it stood.
    public const float MostCorpseDrift = 300f;
    public const float MostCorpseFall = 150f;

    // The chest is dropped from this far over the spot, at most this far down, onto whatever its box first meets. Lower,
    // on a ramp the box started inside the ramp's own surface.
    public const float RestLift = 120f;
    public const float RestDrop = 400f;

    // The most the ground under the chest may lean, in degrees: steeper, it is a step or a slope it would slide off.
    public const float MostTilt = 45f;

    // A tilt reported back may read a hair over the most, from rounding in the player's game.
    private const float TiltSlack = 0.5f;

    // A corpse that moved no more than this since the last look lies still.
    public const float MostStillMove = 10f;

    // With no rest under the spot, the player's game looks for one this far around it: a step off a wall the chest's box
    // starts inside, or off ground too steep under the spot itself.
    public const float LookAround = 75f;

    // A rest a player's game reports is taken this close to the spot across, around it included, and within the drop.
    public const float MostRestDrift = LookAround + 50f;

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

    // Whether a rest a player's game reported belongs to the spot asked about: straight under it, within the drop, on
    // ground that leans no more than the most.
    public static bool IsRestOf(Vector3 spot, DelveChestRest rest)
    {
        var at = rest.Position;
        var across = new Vector2(at.X - spot.X, at.Y - spot.Y).Length();
        return float.IsFinite(at.X) && float.IsFinite(at.Y) && float.IsFinite(at.Z) && float.IsFinite(rest.Pitch) && float.IsFinite(rest.Roll)
               && across <= MostRestDrift && at.Z <= spot.Z + RestLift && at.Z >= spot.Z + RestLift - RestDrop
               && Math.Abs(rest.Pitch) <= MostTilt + TiltSlack && Math.Abs(rest.Roll) <= MostTilt + TiltSlack;
    }

    // Where the chest stands when no game found its rest: at the spot itself, where a creature stood. Set lower, it went
    // under a slope's ground.
    public static DelveChestRest FallbackRest(Vector3 spot) => DelveChestRest.Level(spot);

    // The progress shown while the run fights, then once the chest stands.
    public static DelveBanner BannerOf(DelveChestState state, int creatures) => state switch
    {
        DelveChestState.Open => DelveBanner.Open,
        DelveChestState.Fighting or DelveChestState.Settling or DelveChestState.Placing => creatures == 0 ? DelveBanner.Waiting : DelveBanner.Slain,
        DelveChestState.Waiting or DelveChestState.None =>
            throw new InvalidOperationException($"A delve chest {state} has no progress: only a run that fights or has its chest shows it."),
    };
}
