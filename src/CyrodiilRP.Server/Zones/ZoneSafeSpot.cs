namespace CyrodiilRP.Server.Zones;

// A safe place with the lowest level of the zone it lies in.
internal sealed record ZoneSafeSpot(ZoneSafePlace Place, int FromLevel);
