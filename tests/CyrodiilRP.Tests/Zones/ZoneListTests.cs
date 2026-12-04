using CyrodiilRP.Server;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneListTests
{
    private const uint Valley = 0x343E1;
    private const uint Mythic = 0x340B1;
    private const uint Minotaurs = 0x3F14D;
    private const uint Shore = 0x343AF;
    private const uint Own = 0xFF5A0001;
    private const string OwnId = "FF5A0001";
    private const string FadedWraith = "0001E5F3";
    private const uint FadedWraithForm = 0x1E5F3;
    private const uint Troll = 0x2DBC;
    private const uint Spriggan = 0x1E64B;
    private const uint MountainLion = 0x1E5FA;
    private const uint SwampTroll = 0xBED2;
    private const uint Wisp = 0x1E64A;
    private const uint SkeletonHero = 0x1E5F4;
    private const uint GoblinShaman = 0x1FCB4;

    // The SDK looks this far below the level when a list picks from all levels (LeveledListRoll.EngineLevelDifferenceMax).
    // The lists of 11 to 13 held seven kinds before the pool was widened.
    private const int MostKindsBefore = 7;
    private const int FewestKinds = 6;
    private const int LevelsAboveTheGoldCoast = 30;
    private const uint Wraith = 0x00098301;
    private const uint Ghost = 0x00033E70;
    private const uint AncientGhost = 0x0005D2BC;
    private const int LevelDifferenceMax = 8;

    private static ZoneSettings WithOwnList() => new()
    {
        Lists = [new() { From = "000343E1", To = "000340B1", MinLevel = 11 }],
        KeepLists = ["000343AF"],
        Refill = new() { List = "000340B1", Tries = 2 },
        OwnLists =
        [
            new()
            {
                Id = OwnId,
                Note = "Forest",
                Entries = [new() { Form = "000340B1", List = true, Level = 9, Weight = 3 }, new() { Form = FadedWraith, Level = 12 }],
            },
        ],
    };

    [Fact]
    public void A_zone_with_a_list_of_its_own_rolls_it_where_a_swap_or_a_refill_would_pick_another()
    {
        var settings = WithOwnList();
        var forest = new ZoneDefinition { List = OwnId };
        Assert.Equal(Own, ZoneLevels.ListIn(forest, Valley, 1, 11, settings));
        // Below the swap level too: the zone list holds what the zone rolls at every level of it.
        Assert.Equal(Own, ZoneLevels.ListIn(forest, Valley, 1, 10, settings));
        Assert.Equal(Shore, ZoneLevels.ListIn(forest, Shore, 1, 11, settings));
        Assert.Equal(Own, ZoneLevels.RefillIn(forest, Valley, settings));
        Assert.Equal(Shore, ZoneLevels.RefillIn(forest, Shore, settings));
        Assert.Equal(Valley, ZoneLevels.ListIn(new ZoneDefinition { List = OwnId, RemoveWeak = false }, Valley, 1, 11, settings));
        Assert.Equal(Mythic, ZoneLevels.ListIn(new ZoneDefinition(), Valley, 1, 11, settings));
        Assert.Equal(Mythic, ZoneLevels.RefillIn(new ZoneDefinition(), Valley, settings));
    }

    [Fact]
    public void A_spawner_the_save_hands_over_already_swapped_rolls_the_zones_own_list()
    {
        var settings = WithOwnList();
        var forest = new ZoneDefinition { List = OwnId };
        Assert.Equal(Own, ZoneLevels.ListIn(forest, Mythic, 1, 11, settings));
        Assert.Equal(Own, ZoneLevels.ListIn(forest, Own, 1, 11, settings));
        Assert.Equal(Mythic, ZoneLevels.ListIn(new ZoneDefinition(), Mythic, 1, 11, settings));
        Assert.Equal(Minotaurs, ZoneLevels.ListIn(forest, Minotaurs, 1, 11, settings));
    }

    [Fact]
    public void An_own_list_holds_each_entry_as_many_times_as_its_weight()
    {
        var own = Assert.Single(ZoneCreatureLists.For(WithOwnList(), []));
        Assert.Equal(Own, own.FormId());
        Assert.True(own.AllLevels);
        Assert.False(own.EachCount);
        Assert.Equal(0, own.ChanceNone);
        Assert.Equal(
            [
                new ZoneCreatureListEntry(9, 1, "000340B1", ZoneListEntryKind.List),
                new ZoneCreatureListEntry(9, 1, "000340B1", ZoneListEntryKind.List),
                new ZoneCreatureListEntry(9, 1, "000340B1", ZoneListEntryKind.List),
                new ZoneCreatureListEntry(12, 1, FadedWraith, ZoneListEntryKind.Creature),
            ],
            own.Entries);
    }

    [Fact]
    public void A_list_the_zones_roll_that_the_server_would_not_create_is_missing()
    {
        var settings = WithOwnList();
        settings.Entries = [new() { List = OwnId }];
        Assert.Empty(ZoneCreatureLists.Missing(settings, ZoneCreatureLists.For(settings, ZoneCreatureLists.Game)));
        // Without the game's lists the swap's target and what the own list nests are the same missing list.
        Assert.Equal([Mythic], ZoneCreatureLists.Missing(settings, ZoneCreatureLists.For(settings, [])));
        // The game's lists alone lack the zone's own.
        Assert.Equal([Own], ZoneCreatureLists.Missing(settings, ZoneCreatureLists.Game));
        // A list brings the lists it nests: the mythic list without its minotaurs lacks them.
        var mythicAlone = ZoneCreatureLists.Game.Where(list => list.FormId() == Mythic).ToList();
        Assert.Equal([Minotaurs], ZoneCreatureLists.Missing(new ZoneSettings { Refill = new() { List = "000340B1", Tries = 1 } }, mythicAlone));
        Assert.Empty(ZoneCreatureLists.Missing(new ZoneSettings { Refill = new() { List = "000340B1" } }, []));
    }

    [Fact]
    public void A_wrong_own_list_stops_the_start()
    {
        WithOwnList().RequireValid();
        Assert.Throws<InvalidOperationException>(() => With(list => list.Id = "000340B1").RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries = []).RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Form = "mythic").RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Form = OwnId).RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Form = "FF5A0002").RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Weight = 0).RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Weight = ZoneOwnListEntry.MostWeight + 1).RequireValid());
        Assert.Throws<InvalidOperationException>(() => With(list => list.Entries[0].Level = 0).RequireValid());

        var twice = WithOwnList();
        twice.OwnLists.Add(twice.OwnLists[0]);
        Assert.Throws<InvalidOperationException>(twice.RequireValid);
    }

    [Theory]
    [InlineData(OwnId, nameof(ZoneMode.Fixed), 9, true)]
    [InlineData(OwnId, nameof(ZoneMode.Fixed), 8, false)]
    [InlineData(OwnId, nameof(ZoneMode.ScalesAbove), 9, true)]
    [InlineData(OwnId, nameof(ZoneMode.PartyLowest), 9, false)]
    [InlineData("FF5A0009", nameof(ZoneMode.Fixed), 11, false)]
    [InlineData("000340B1", nameof(ZoneMode.Fixed), 11, false)]
    [InlineData("forest", nameof(ZoneMode.Fixed), 11, false)]
    public void A_zone_names_an_own_list_with_an_entry_at_its_lowest_level(string list, string mode, int minLevel, bool valid)
    {
        var settings = WithOwnList();
        settings.Entries = [new() { Id = "forest", Name = new() { ["en"] = "Forest", ["pl"] = "Las" }, Mode = Enum.Parse<ZoneMode>(mode), MinLevel = minLevel, MaxLevel = 13, List = list }];
        if (valid)
            settings.RequireValid();
        else
            Assert.Throws<InvalidOperationException>(settings.RequireValid);
    }

    [Fact]
    public void The_shipped_zones_roll_only_lists_the_server_creates()
    {
        var settings = ZoneTests.Shipped();
        Assert.True(settings.RegisterLists);
        var lists = ZoneCreatureLists.For(settings, ZoneCreatureLists.Game);
        Assert.Empty(ZoneCreatureLists.Missing(settings, lists));
        Assert.Equal(lists.Count, lists.Select(list => list.FormId()).Distinct().Count());
        Assert.All(lists, list => Assert.NotEqual(0u, list.FormId()));
        Assert.All(lists.SelectMany(list => list.Entries), entry => Assert.NotEqual(0u, entry.FormId()));
        Assert.All(ZoneCreatureLists.Game, list => Assert.False(ZoneOwnList.IsOurs(list.FormId())));

        var mythic = Assert.Single(ZoneCreatureLists.Game, list => list.FormId() == Mythic);
        Assert.Equal("LL1MythicEnemy100", mythic.EditorId);
        Assert.Equal(7, mythic.Entries.Count);
        Assert.Contains(mythic.Entries, entry => entry.Kind == ZoneListEntryKind.List && entry.FormId() == Minotaurs);
    }

    [Theory]
    [InlineData("great-forest", "FF5A0001", MountainLion)]
    [InlineData("great-forest-fallback", "FF5A0001", MountainLion)]
    [InlineData("jerall", "FF5A0002", MountainLion)]
    [InlineData("jerall-fallback", "FF5A0002", MountainLion)]
    [InlineData("blackwood", "FF5A0003", SwampTroll)]
    [InlineData("blackwood-fallback", "FF5A0003", SwampTroll)]
    public void A_shipped_zone_from_11_to_13_rolls_many_kinds_none_above_a_fifth_and_few_that_no_plain_weapon_harms(string zoneId, string listId, uint third)
    {
        var settings = ZoneTests.Shipped();
        var zone = Assert.Single(settings.Entries, entry => entry.Id == zoneId);
        Assert.Equal((11, 13, listId), (zone.MinLevel, zone.MaxLevel, zone.List));
        var own = Assert.Single(ZoneCreatureLists.For(settings, []), list => list.Id == listId);

        for (var level = zone.MinLevel; level <= zone.MaxLevel; level++)
        {
            var picked = own.Entries.Where(entry => entry.Level <= level && entry.Level >= level - LevelDifferenceMax).ToList();
            Assert.Equal(own.Entries.Count(entry => entry.Level <= level), picked.Count);
            double Share(uint creature) => picked.Count(entry => entry.FormId() == creature) / (double)picked.Count;
            var kinds = picked.Select(entry => entry.FormId()).Distinct().ToList();
            Assert.True(kinds.Count >= MostKindsBefore * 2 - 4, $"{zoneId} at {level} rolls {kinds.Count} kinds");
            Assert.All(kinds, creature => Assert.InRange(Share(creature), 0.01, 0.2));
            Assert.All(new[] { Troll, Spriggan, third }, creature => Assert.InRange(Share(creature), 0.12, 0.2));
            Assert.InRange(Share(Wisp) + Share(FadedWraithForm), 0.01, 0.08);
            Assert.InRange(Share(GoblinShaman), 0, 0.03);
        }
    }

    [Theory]
    [InlineData("colovian-highlands", "FF5A0004")]
    [InlineData("kvatch", "FF5A0004")]
    [InlineData("kvatch-fallback", "FF5A0004")]
    [InlineData("west-weald", "FF5A0005")]
    [InlineData("west-weald-fallback", "FF5A0005")]
    public void A_shipped_zone_from_14_to_17_has_its_own_list_where_the_mythic_list_is_the_largest_part(string zoneId, string listId)
    {
        var settings = ZoneTests.Shipped();
        var zone = Assert.Single(settings.Entries, entry => entry.Id == zoneId);
        Assert.Equal(listId, zone.List);
        var own = Assert.Single(ZoneCreatureLists.For(settings, []), list => list.Id == listId);

        for (var level = zone.MinLevel; level <= zone.MaxLevel; level++)
        {
            var picked = own.Entries.Where(entry => entry.Level <= level && entry.Level >= level - LevelDifferenceMax).ToList();
            var mythic = picked.Count(entry => entry.FormId() == Mythic);
            // Every entry is within reach of the level, so none is the lone fallback the game picks below it.
            Assert.Equal(own.Entries.Count(entry => entry.Level <= level), picked.Count);
            Assert.InRange(mythic / (double)picked.Count, 0.25, 0.5);
            Assert.All(picked.Where(entry => entry.FormId() != Mythic).GroupBy(entry => entry.FormId()), kind => Assert.True(kind.Count() < mythic));
        }
        Assert.Contains(own.Entries, entry => entry.Kind == ZoneListEntryKind.Creature);
    }

    [Theory]
    [InlineData("imperial-city", "FF5A0006")]
    [InlineData("imperial-city-fallback", "FF5A0006")]
    [InlineData("heartlands", "FF5A0006")]
    [InlineData("cheydinhal", "FF5A0007")]
    [InlineData("cheydinhal-fallback", "FF5A0007")]
    [InlineData("nibenay", "FF5A0008")]
    [InlineData("nibenay-fallback", "FF5A0008")]
    [InlineData("gold-coast", "FF5A0009")]
    [InlineData("gold-coast-fallback", "FF5A0009")]
    public void A_shipped_zone_below_11_or_from_18_has_a_list_of_its_own_with_an_entry_in_reach_at_every_level(string zoneId, string listId)
    {
        var settings = ZoneTests.Shipped();
        var zone = Assert.Single(settings.Entries, entry => entry.Id == zoneId);
        Assert.Equal(listId, zone.List);
        var own = Assert.Single(ZoneCreatureLists.For(settings, []), list => list.Id == listId);
        var highest = zone.Mode == ZoneMode.ScalesAbove ? zone.MinLevel + LevelsAboveTheGoldCoast : zone.MaxLevel;
        for (var level = zone.MinLevel; level <= highest; level++)
        {
            var top = own.Entries.Where(entry => entry.Level <= level).Max(entry => entry.Level);
            var picked = own.Entries.Where(entry => entry.Level <= level && entry.Level >= top - LevelDifferenceMax).ToList();
            Assert.True(picked.Select(entry => entry.FormId()).Distinct().Count() >= FewestKinds, $"{zoneId} at {level}");
        }
    }

    [Fact]
    public void No_shipped_zone_below_11_rolls_a_creature_that_no_plain_weapon_harms()
    {
        var settings = ZoneTests.Shipped();
        var lists = settings.Entries.Where(zone => zone.List.Length > 0 && zone.MinLevel < 11).Select(zone => zone.ListForm()).ToHashSet();
        Assert.NotEmpty(lists);
        Assert.All(settings.OwnLists.Where(own => lists.Contains(own.FormId())).SelectMany(own => own.Entries),
            entry => Assert.DoesNotContain(entry.FormId(), new[] { Wisp, FadedWraithForm, Wraith, Ghost, AncientGhost }));
    }

    [Fact]
    public void The_sewers_keep_the_shared_lists() =>
        Assert.Empty(Assert.Single(ZoneTests.Shipped().Entries, entry => entry.Id == "imperial-sewers").List);

    private static ZoneSettings With(Action<ZoneOwnList> change)
    {
        var settings = WithOwnList();
        change(settings.OwnLists[0]);
        return settings;
    }
}
