using System.Numerics;

namespace CyrodiilRP.Server.Building;

internal static class PlotLockRules
{
    // How far from a player the container or door they lock may stand, in centimetres.
    public const float Reach = 250f;

    // The game's lock that needs a key: no lockpick or spell opens it.
    public const int NeedsKeyLevel = 100;

    // Who may build on the plot opens what is locked on it, anyone opens what is not, and anyone inside a home goes out: a
    // lock keeps others out, never in.
    public static bool MayPass(bool locked, bool mayBuild, bool insideHome) => !locked || mayBuild || insideHome;

    // The nearest of the containers and doors within reach, null for none.
    public static T? Nearest<T>(IEnumerable<T> candidates, Func<T, Vector3> at, Vector3 player) where T : class =>
        candidates.Select(candidate => new { Candidate = candidate, Distance = Vector3.Distance(at(candidate), player) })
            .Where(near => near.Distance <= Reach)
            .MinBy(near => near.Distance)?.Candidate;
}
