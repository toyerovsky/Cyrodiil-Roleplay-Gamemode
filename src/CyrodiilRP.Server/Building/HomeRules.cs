namespace CyrodiilRP.Server.Building;

internal static class HomeRules
{
    // Who was sent in or out and is not there yet after this long is given up on, in milliseconds.
    public const long TripLastsMs = 60_000;

    // Who comes out faces away from where they faced going in.
    public const float TurnedAround = 180f;

    // How far over a door marker or the arrival one is put, in centimetres: a position written lands a little under the
    // floor, so one drops onto it instead.
    public const float ArrivalLift = 100f;
}
