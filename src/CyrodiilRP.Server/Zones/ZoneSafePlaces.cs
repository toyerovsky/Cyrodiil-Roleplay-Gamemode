using System.Numerics;

namespace CyrodiilRP.Server.Zones;

// Where a character comes back after dying (docs/features/zones.md, Safe places).
internal static class ZoneSafePlaces
{
    // Each place with the lowest level of its zone. A place outside every zone is left out.
    public static List<ZoneSafeSpot> In(ZoneSettings settings, ZoneMap map)
    {
        var spots = new List<ZoneSafeSpot>();
        foreach (var place in settings.SafePlaces)
        {
            if (map.Find(ZoneCell.AtOutside(place.At())) is { } zone)
                spots.Add(new ZoneSafeSpot(place, LowestLevel(zone)));
        }
        return spots;
    }

    // The nearest place in a zone that begins at or below the character's level, so nobody comes back among creatures
    // above them. Null when there is no such place.
    public static ZoneSafeSpot? Nearest(IEnumerable<ZoneSafeSpot> spots, Vector3 from, int level) =>
        spots.Where(spot => spot.FromLevel <= Math.Max(level, ZoneLevels.Minimum))
            .MinBy(spot => Vector2.DistanceSquared(Flat(spot.Place.At()), Flat(from)));

    public static int LowestLevel(ZoneDefinition zone) => zone.Mode switch
    {
        ZoneMode.Fixed or ZoneMode.Gradient or ZoneMode.ScalesAbove => zone.MinLevel,
        ZoneMode.PartyLowest => ZoneLevels.Minimum,
    };

    private static Vector2 Flat(Vector3 point) => new(point.X, point.Y);
}
