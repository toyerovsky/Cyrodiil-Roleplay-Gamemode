namespace CyrodiilRP.Server.Building;

// Where a character is on the way into a home and out of it.
internal enum HomeTripStage
{
    // Sent in, and not yet standing in the home's interior.
    Entering,

    Inside,

    // Sent out, and not yet standing outside the home's interior.
    Leaving,
}
