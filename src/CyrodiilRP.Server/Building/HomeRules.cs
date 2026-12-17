using System.Numerics;

namespace CyrodiilRP.Server.Building;

internal static class HomeRules
{
    // Who was sent in or out and is not there yet after this long is given up on, in milliseconds.
    public const long TripLastsMs = 60_000;

    // Who comes out faces away from where they faced going in.
    public const float TurnedAround = 180f;

    // How far over a door marker or the arrival one is put, in centimetres: a position written lands a little under the
    // floor, so one drops onto it instead. 100 left the feet some 80 cm in the air.
    public const float ArrivalLift = 30f;

    // How long after coming in, or after the hold lets go, a character takes no harm, in milliseconds: the fall onto the
    // floor, or through it before the shell stood, is not theirs.
    public const long LandingGraceMs = 5_000;

    // Who stands this far under the arrival spot fell through the home, in centimetres.
    public const float FallenDepth = 1_000f;

    // A position further than this from the arrival spot, across, is the server's reading from before the load, not a fall.
    public const float FallenReach = 5_000f;

    // How far from the door one comes out, in centimetres: put back against it, the game pushes the character off.
    public const float StepFromDoor = 50f;

    public static bool HasFallen(Vector3 position, Vector3 arrival) =>
        position.Z < arrival.Z - FallenDepth && Vector2.Distance(new Vector2(position.X, position.Y), new Vector2(arrival.X, arrival.Y)) <= FallenReach;

    // Where one stood going in, a step further from the door and lifted as an arrival is. Right on the door, only lifted.
    public static HomeSpot StepAway(HomeSpot stood, Vector3 door)
    {
        var lifted = stood with { Position = stood.Position + new Vector3(0f, 0f, ArrivalLift) };
        var away = new Vector2(stood.Position.X - door.X, stood.Position.Y - door.Y);
        if (away.LengthSquared() < 1f)
            return lifted;

        return lifted with { Position = lifted.Position + new Vector3(Vector2.Normalize(away) * StepFromDoor, 0f) };
    }

    // On the way in or out, held, or inside within the grace.
    public static bool Spares(HomeTrip trip, bool isHeld, long nowMs) => trip.Stage switch
    {
        HomeTripStage.Entering or HomeTripStage.Leaving => true,
        HomeTripStage.Inside => isHeld || nowMs < trip.SparedUntilMs,
    };
}
