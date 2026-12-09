using OblivionMP.SDK.Serverside;

namespace CyrodiilRP.Server.Ground;

internal static class GroundClearingRules
{
    // The world's own items (seeded, persistent, or of the game files) stay: only what a player dropped goes.
    public static bool IsLeftByPlayer(uint refId, int seededCount, bool isPersistent) =>
        ServerRefIds.IsServerMade(refId) && seededCount == 0 && !isPersistent;

    // The warnings, the longest first, then the clearing at the round's end.
    public static IReadOnlyList<GroundClearingStep> RoundOf(TimeSpan every, IReadOnlyList<int> warnSeconds)
    {
        var steps = warnSeconds
            .OrderByDescending(seconds => seconds)
            .Select(seconds => new GroundClearingStep(every - TimeSpan.FromSeconds(seconds), GroundClearingStepKind.Warn, seconds))
            .ToList();
        steps.Add(new GroundClearingStep(every, GroundClearingStepKind.Clear, 0));
        return steps;
    }
}
