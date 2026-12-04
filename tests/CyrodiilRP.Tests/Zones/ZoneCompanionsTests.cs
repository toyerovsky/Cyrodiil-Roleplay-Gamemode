using System.Numerics;
using System.Text.Json;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneCompanionsTests
{
    private const int FewestOtherKinds = 4;
    private const uint Troll = 0x00002DBC;
    private const uint Wolf = 0x0006E912;
    private const uint MinotaurLordWithoutWeapon = 0x0003F14B;
    private const uint Goblin = 0x0001FCB1;
    private const uint Skeleton = 0x00024DDB;
    private const uint BretonMan = 0x00000101;
    private const uint OtherBretonMan = 0x00000102;
    private const uint BretonWoman = 0x00000103;
    private const uint HighElfMan = 0x00000104;

    private static readonly ZoneCompanionSettings Rules = new() { Alone = ["00002DBC"], Pairs = ["0006E912"] };

    private static readonly IReadOnlyDictionary<uint, ZonePerson> People = new[]
    {
        new ZonePerson("00000101", "Breton", false),
        new ZonePerson("00000102", "Breton", false),
        new ZonePerson("00000103", "Breton", true),
        new ZonePerson("00000104", "HighElf", false),
    }.ToDictionary(person => person.FormId());

    [Theory]
    [InlineData(0u)]
    [InlineData(0x0001A2B3u)]
    [InlineData(uint.MaxValue)]
    public void A_companion_stands_a_few_steps_off_on_the_same_height(uint spawner)
    {
        var at = new Vector3(1000f, -2000f, 300f);
        var beside = ZoneCompanions.Beside(at, spawner);
        Assert.Equal(ZoneCompanions.Distance, Vector3.Distance(at, beside), 2);
        Assert.Equal(at.Z, beside.Z);
        Assert.Equal(beside, ZoneCompanions.Beside(at, spawner));
    }

    [Fact]
    public void A_companion_faces_another_way_and_companions_are_on_unless_turned_off()
    {
        Assert.NotEqual(90f, ZoneCompanions.Facing(90f));
        Assert.InRange(ZoneCompanions.Facing(350f), 0f, 360f);
        Assert.True(new ZoneSettings().Companions.Enabled);
    }

    [Fact]
    public void Who_stands_beside_a_creature_follows_from_what_it_is_and_from_the_list_that_rolled_it()
    {
        Assert.Equal(ZoneCompanionKind.Nobody, ZoneCompanions.KindFor(Troll, true, Rules, People));
        Assert.Equal(ZoneCompanionKind.Nobody, ZoneCompanions.KindFor(Troll, false, Rules, People));
        Assert.Equal(ZoneCompanionKind.SameForm, ZoneCompanions.KindFor(Wolf, true, Rules, People));
        Assert.Equal(ZoneCompanionKind.OtherCreature, ZoneCompanions.KindFor(Goblin, true, Rules, People));
        // A lair's, a shore's or a dungeon's own list keeps the game's kinds together.
        Assert.Equal(ZoneCompanionKind.SameForm, ZoneCompanions.KindFor(Goblin, false, Rules, People));
        Assert.Equal(ZoneCompanionKind.OtherPerson, ZoneCompanions.KindFor(BretonMan, false, Rules, People));
        Assert.Equal(ZoneCompanionKind.OtherPerson, ZoneCompanions.KindFor(BretonMan, true, Rules, People));
    }

    [Fact]
    public void A_person_gets_one_of_another_race_or_sex_or_else_another_person()
    {
        Assert.Equal(BretonWoman, ZoneCompanions.OtherPerson(BretonMan, [BretonMan, Wolf, OtherBretonMan, BretonWoman, HighElfMan], People));
        Assert.Equal(HighElfMan, ZoneCompanions.OtherPerson(BretonMan, [HighElfMan], People));
        Assert.Equal(OtherBretonMan, ZoneCompanions.OtherPerson(BretonMan, [BretonMan, OtherBretonMan, Wolf], People));
        Assert.Equal(0u, ZoneCompanions.OtherPerson(BretonMan, [BretonMan, Wolf, Goblin], People));
        Assert.Equal(0u, ZoneCompanions.OtherPerson(BretonMan, [], People));
    }

    [Fact]
    public void A_creature_gets_another_kind_that_is_no_person_and_no_animal_of_a_pair()
    {
        Assert.Equal(Skeleton, ZoneCompanions.OtherCreature(Goblin, [Goblin, Wolf, BretonMan, Skeleton, Troll], Rules, People));
        Assert.Equal(Troll, ZoneCompanions.OtherCreature(Goblin, [Troll], Rules, People));
        Assert.Equal(0u, ZoneCompanions.OtherCreature(Goblin, [Goblin, Wolf, Goblin], Rules, People));
    }

    [Theory]
    [InlineData(6, false, 0, 0, 12, 6)]
    [InlineData(14, false, 0, 0, 9, 9)]
    [InlineData(-2, true, 0, 0, 10, 8)]
    [InlineData(-5, true, 13, 0, 10, 10)]
    [InlineData(3, true, 0, 12, 20, 12)]
    [InlineData(-4, true, 0, 0, 2, 1)]
    public void A_companions_items_are_rolled_at_the_level_the_sdk_rolls_its_own_creatures_at(int own, bool followsPlayer, int lowest, int highest, int spawned, int expected)
    {
        Assert.Equal(expected, ZoneCompanions.InventoryLevel(own, followsPlayer, lowest, highest, spawned));
    }

    [Fact]
    public void The_games_people_load_with_a_race_and_a_sex()
    {
        var people = ZonePeople.Game;
        Assert.True(people.Count > 300);
        Assert.All(people.Values, person => Assert.False(string.IsNullOrWhiteSpace(person.Race)));
        Assert.Contains(people.Values, person => person.Female);
        Assert.Contains(people.Values, person => !person.Female);
        Assert.Throws<JsonException>(() => ZonePeople.Load("{"));
    }

    [Fact]
    public void The_shipped_companions_name_creatures_by_form_and_no_creature_is_both_alone_and_of_a_pair()
    {
        var companions = ShippedZones().Companions;
        Assert.True(companions.LeavesAlone(Troll));
        Assert.True(companions.LeavesAlone(MinotaurLordWithoutWeapon));
        Assert.True(companions.KeepsToItsKind(Wolf));
        Assert.True(companions.IsValid());
        Assert.NotEmpty(companions.Alone);
        Assert.NotEmpty(companions.Pairs);
        Assert.Empty(companions.Alone.Intersect(companions.Pairs));
        Assert.False(new ZoneCompanionSettings { Alone = ["troll"] }.IsValid());
    }

    [Fact]
    public void Every_shipped_zone_list_rolls_at_least_four_kinds_a_companion_can_be_at_the_zones_lowest_level()
    {
        var zones = ShippedZones();
        foreach (var zone in zones.Entries.Where(zone => zone.List.Length > 0))
        {
            var own = zones.OwnLists.Single(list => list.FormId() == zone.ListForm());
            var kinds = own.Entries.Where(entry => entry.Level <= zone.MinLevel && !entry.List && !zones.Companions.KeepsToItsKind(entry.FormId()))
                .Select(entry => entry.Form).Distinct().Count();
            Assert.True(kinds >= FewestOtherKinds, $"{zone.Id} rolls {kinds} kinds at level {zone.MinLevel}");
        }
    }

    [Fact]
    public void No_shipped_zone_list_rolls_a_creature_the_zone_removes_at_any_of_its_levels()
    {
        var zones = ShippedZones();
        foreach (var zone in zones.Entries.Where(zone => zone.List.Length > 0))
        {
            var own = zones.OwnLists.Single(list => list.FormId() == zone.ListForm());
            var removed = own.Entries.Where(entry => !entry.List
                && zones.Remove.Any(removal => removal.CreatureForm() == entry.FormId()
                    && (zone.Mode is ZoneMode.ScalesAbove or ZoneMode.PartyLowest || zone.MaxLevel >= removal.FromLevel))).ToList();
            Assert.True(removed.Count == 0, $"{zone.Id} rolls {string.Join(", ", removed.Select(entry => entry.Note))}, which it removes");
        }
    }

    private static ZoneSettings ShippedZones() => ZoneTests.Shipped();
}
