using System.Numerics;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneSafePlacesTests
{
    private const int FewestPlaces = 20;
    private const int HighestLevel = 30;

    private static readonly ZoneSafeSpot Start = Spot("start", 0f, 0f, 1);
    private static readonly ZoneSafeSpot Wall = Spot("wall", 10_000f, 0f, 11);
    private static readonly ZoneSafeSpot Coast = Spot("coast", 20_000f, 0f, 18);
    private static readonly ZoneSafeSpot[] Spots = [Start, Wall, Coast];

    [Theory]
    [InlineData(1, 19_000f, "start")]
    [InlineData(10, 19_000f, "start")]
    [InlineData(11, 19_000f, "wall")]
    [InlineData(17, 19_000f, "wall")]
    [InlineData(18, 19_000f, "coast")]
    [InlineData(14, 1_000f, "start")]
    [InlineData(30, 9_000f, "wall")]
    public void A_character_comes_back_at_the_nearest_place_of_a_zone_that_begins_at_or_below_its_level(int level, float diedAt, string expected)
    {
        Assert.Equal(expected, ZoneSafePlaces.Nearest(Spots, new Vector3(diedAt, 0f, 500f), level)?.Place.Note);
    }

    [Fact]
    public void A_level_below_the_first_counts_as_the_first()
    {
        Assert.Same(Start, ZoneSafePlaces.Nearest(Spots, new Vector3(20_000f, 0f, 0f), 0));
    }

    [Fact]
    public void Height_does_not_count_in_the_distance()
    {
        var low = Spot("low", 0f, 0f, 1);
        var near = Spot("near", 1_000f, 0f, 1);
        Assert.Same(near, ZoneSafePlaces.Nearest([low, near], new Vector3(900f, 0f, 50_000f), 1));
    }

    [Fact]
    public void No_place_at_the_level_is_no_place()
    {
        Assert.Null(ZoneSafePlaces.Nearest([Wall], Vector3.Zero, 5));
    }

    [Fact]
    public void Every_shipped_safe_place_is_valid_and_lies_in_a_zone()
    {
        var zones = ZoneTests.Shipped();
        Assert.All(zones.SafePlaces, place => Assert.True(place.IsValid(), place.Note));
        Assert.True(zones.SafePlaces.Count >= FewestPlaces);
        Assert.Equal(zones.SafePlaces.Count, ZoneSafePlaces.In(zones, new ZoneMap(zones)).Count);
    }

    [Fact]
    public void The_shipped_safe_places_give_every_level_a_place_and_none_above_it()
    {
        var zones = ZoneTests.Shipped();
        var spots = ZoneSafePlaces.In(zones, new ZoneMap(zones));
        foreach (var from in spots.Select(spot => spot.Place.At()))
        {
            for (var level = 1; level <= HighestLevel; level++)
            {
                var home = ZoneSafePlaces.Nearest(spots, from, level);
                Assert.NotNull(home);
                Assert.True(home.FromLevel <= level, $"level {level} comes back at {home.Place.Note}");
            }
        }
    }

    [Fact]
    public void The_shipped_fixed_safe_place_is_one_of_the_places_or_empty()
    {
        var zones = ZoneTests.Shipped();
        Assert.True(zones.FixedSafePlace.Length == 0 || zones.SafePlaces.Any(place => place.Note == zones.FixedSafePlace));
    }

    [Fact]
    public void A_shipped_place_note_names_the_level_its_zone_begins_at()
    {
        var zones = ZoneTests.Shipped();
        Assert.All(ZoneSafePlaces.In(zones, new ZoneMap(zones)), spot => Assert.EndsWith($", from level {spot.FromLevel}", spot.Place.Note, StringComparison.Ordinal));
    }

    private static ZoneSafeSpot Spot(string note, float x, float y, int fromLevel) =>
        new(new ZoneSafePlace { Note = note, Position = [x, y, 0f] }, fromLevel);
}
