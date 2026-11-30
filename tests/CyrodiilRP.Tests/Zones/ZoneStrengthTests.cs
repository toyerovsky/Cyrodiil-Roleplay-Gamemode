using CyrodiilRP.Server;
using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Tests.Zones;

public sealed class ZoneStrengthTests
{
    private const uint Valley = 0x343E1;
    private const uint Forest = 0x343DD;
    private const uint Mountains = 0x343DF;
    private const uint Mythic = 0x340B1;
    private const uint Nuisance = 0x34080;
    private const uint Rat = 0x25314;
    private const uint TimberWolf = 0x1E5F6;
    private const uint Troll = 0x1E5E7;
    private const uint Shore = 0x343AF;
    private const uint MudCrab = 0xB7F;

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(5, 0, 4)]
    [InlineData(3, 4, 4)]
    [InlineData(10, 0, 6)]
    [InlineData(20, 0, 6)]
    public void Gradient_uses_radial_distance_rounding_and_a_clamped_radius(int x, int y, int expected)
    {
        var zone = new ZoneDefinition { Mode = ZoneMode.Gradient, MinLevel = 1, MaxLevel = 6, Origin = [0, 0], Radius = 10 };
        Assert.Equal(expected, ZoneLevels.ForCell(zone, new ZoneCell(default, default, x, y), 40));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 1.1)]
    [InlineData(11, 1.25)]
    [InlineData(14, 1.4)]
    [InlineData(18, 1.6)]
    public void Unset_npc_strength_defaults_to_the_zones_band(int minimum, double expected)
    {
        var zone = new ZoneDefinition { MinLevel = minimum };
        Assert.Equal(expected, zone.NpcHealth);
        Assert.Equal(expected, zone.NpcDamage);
    }

    [Fact]
    public void Strength_divides_damage_to_a_creature_and_multiplies_its_own_hits()
    {
        var settings = new ZoneSettings();
        Assert.Equal(-10, ZoneLevels.Strength(-30, false, 3, 3, 1, settings), 4);
        Assert.Equal(-30, ZoneLevels.Strength(-10, true, 3, 3, 1, settings), 4);
        // A second player in the cell adds the group health, the creature's hits stay the same.
        Assert.Equal(-10, ZoneLevels.Strength(-48, false, 3, 3, 2, settings), 4);
        Assert.Equal(-30, ZoneLevels.Strength(-10, true, 3, 3, 6, settings), 4);
        Assert.Equal(10, ZoneLevels.Strength(10, false, 3, 3, 1, settings));
    }

    [Fact]
    public void A_weak_list_swaps_from_its_level_and_only_for_its_share()
    {
        IReadOnlyList<ZoneListSwap> swaps =
        [
            new() { From = "000343E1", To = "000343DD", MinLevel = 8 },
            new() { From = "000343DF", To = "000340B1", MinLevel = 8, Share = 0.5 },
        ];
        Assert.Equal(Valley, ZoneLevels.ListFor(Valley, 1, 7, swaps));
        Assert.Equal(Forest, ZoneLevels.ListFor(Valley, 1, 8, swaps));
        Assert.Equal(Forest, ZoneLevels.ListFor(Forest, 1, 20, swaps));
        var swapped = Enumerable.Range(1, 2000).Count(reference => ZoneLevels.ListFor(Mountains, (uint)reference, 12, swaps) == Mythic);
        Assert.InRange(swapped, 900, 1100);
        // The same spawner always lands on the same side.
        Assert.Equal(ZoneLevels.ListFor(Mountains, 0xABCDu, 12, swaps), ZoneLevels.ListFor(Mountains, 0xABCDu, 12, swaps));
    }

    [Fact]
    public void Of_a_lists_swaps_the_highest_level_the_zone_reaches_is_used()
    {
        IReadOnlyList<ZoneListSwap> swaps =
        [
            new() { From = "000343E1", To = "000340B1", MinLevel = 11 },
            new() { From = "000343E1", To = "000343DD", MinLevel = 8 },
            new() { From = "000343DF", To = "000340B1", MinLevel = 8, Share = 0.5 },
            new() { From = "000343DF", To = "000340B1", MinLevel = 11 },
        ];
        Assert.Equal(Valley, ZoneLevels.ListFor(Valley, 1, 7, swaps));
        Assert.Equal(Forest, ZoneLevels.ListFor(Valley, 1, 10, swaps));
        Assert.Equal(Mythic, ZoneLevels.ListFor(Valley, 1, 11, swaps));
        Assert.All(Enumerable.Range(1, 200), reference => Assert.Equal(Mythic, ZoneLevels.ListFor(Mountains, (uint)reference, 11, swaps)));
        Assert.Contains(Enumerable.Range(1, 200), reference => ZoneLevels.ListFor(Mountains, (uint)reference, 10, swaps) == Mountains);
    }

    [Fact]
    public void A_zone_that_keeps_the_games_creatures_keeps_the_games_lists()
    {
        var settings = new ZoneSettings { Lists = [new() { From = "00034080", To = "000340B1", MinLevel = 8 }] };
        Assert.Equal(Mythic, ZoneLevels.ListIn(new ZoneDefinition(), Nuisance, 1, 9, settings));
        Assert.Equal(Nuisance, ZoneLevels.ListIn(new ZoneDefinition { RemoveWeak = false }, Nuisance, 1, 9, settings));
    }

    [Fact]
    public void Weak_creatures_go_from_their_level_except_where_a_zone_keeps_them_and_a_safe_zone_keeps_none()
    {
        var settings = new ZoneSettings { Remove = [new() { Creature = "00025314", FromLevel = 8 }, new() { Creature = "0001E5F6", FromLevel = 11 }] };
        var wild = new ZoneDefinition();
        Assert.False(ZoneLevels.Removes(wild, Rat, Forest, 7, settings));
        Assert.True(ZoneLevels.Removes(wild, Rat, Forest, 8, settings));
        Assert.False(ZoneLevels.Removes(wild, TimberWolf, Forest, 10, settings));
        Assert.True(ZoneLevels.Removes(wild, TimberWolf, Forest, 11, settings));
        Assert.False(ZoneLevels.Removes(wild, Troll, Forest, 20, settings));
        Assert.False(ZoneLevels.Removes(new ZoneDefinition { RemoveWeak = false }, Rat, Forest, 10, settings));
        Assert.True(ZoneLevels.Removes(new ZoneDefinition { Spawns = false }, Troll, Forest, 1, settings));
    }

    [Fact]
    public void A_kept_list_keeps_its_creatures_and_its_list_in_every_zone()
    {
        var settings = new ZoneSettings
        {
            KeepLists = ["000343AF"],
            Lists = [new() { From = "000343AF", To = "000340B1", MinLevel = 8 }],
            Remove = [new() { Creature = "00000B7F", FromLevel = 8 }],
            Refill = new() { List = "000340B1", Tries = 10 },
        };
        var wild = new ZoneDefinition();
        Assert.Equal(Shore, ZoneLevels.ListIn(wild, Shore, 1, 20, settings));
        Assert.False(ZoneLevels.Removes(wild, MudCrab, Shore, 20, settings));
        Assert.True(ZoneLevels.Removes(wild, MudCrab, Forest, 20, settings));
        Assert.True(ZoneLevels.Removes(new ZoneDefinition { Spawns = false }, MudCrab, Shore, 1, settings));
        Assert.Equal(Shore, ZoneLevels.RefillIn(wild, Shore, settings));
    }

    [Fact]
    public void An_empty_spawner_rolls_again_from_the_refill_list_or_its_own_where_the_game_is_kept()
    {
        var settings = new ZoneSettings { Refill = new() { List = "000340B1", Tries = 2 } };
        Assert.Equal(Mythic, ZoneLevels.RefillIn(new ZoneDefinition(), Forest, settings));
        Assert.Equal(Nuisance, ZoneLevels.RefillIn(new ZoneDefinition { RemoveWeak = false }, Nuisance, settings));
        Assert.True(settings.Refill.Allows(0));
        Assert.True(settings.Refill.Allows(1));
        Assert.False(settings.Refill.Allows(2));
        Assert.False(new ZoneRefill().Allows(0));
        new ZoneSettings().RequireValid();
        Assert.Throws<InvalidOperationException>(() => new ZoneSettings { Refill = new() { Tries = 1 } }.RequireValid());
        Assert.Throws<InvalidOperationException>(() => new ZoneSettings { Refill = new() { List = "000340B1", Tries = ZoneRefill.MostTries + 1 } }.RequireValid());
        Assert.Throws<InvalidOperationException>(() => new ZoneSettings { KeepLists = ["shore"] }.RequireValid());
    }

    [Fact]
    public void Hand_placed_creatures_take_the_fixed_multipliers_only_in_strong_zones()
    {
        var placed = new ZoneFixedStrength { FromLevel = 8, Health = 3, Damage = 3, Creatures = ["0008DFE8"] };
        Assert.True(placed.Applies(0x8DFE8, 8));
        Assert.False(placed.Applies(0x8DFE8, 7));
        Assert.False(placed.Applies(Rat, 12));
    }

    [Fact]
    public void The_shipped_zones_hold_Petes_decisions()
    {
        var settings = ZoneTests.Shipped();
        settings.RequireValid();
        var sewers = Assert.Single(settings.Entries, zone => zone.Id == "imperial-sewers");
        Assert.Equal((8, 10, 3.0, 3.0, false), (sewers.MinLevel, sewers.MaxLevel, sewers.NpcHealth, sewers.NpcDamage, sewers.RemoveWeak));
        Assert.All(settings.Entries.Where(zone => zone.Id.StartsWith("blue-road", StringComparison.Ordinal)), zone => Assert.False(zone.Spawns));
        Assert.All(settings.Entries.Where(zone => !zone.Id.StartsWith("blue-road", StringComparison.Ordinal)), zone => Assert.True(zone.Spawns));
        Assert.Equal(4, settings.Patrols.Count);
        Assert.True(settings.Patrols.Count <= ZoneGuards.MostPatrols);
        Assert.Equal((8, 1.5, 2.0), (settings.FixedStrength.FromLevel, settings.FixedStrength.Health, settings.FixedStrength.Damage));
        // A list has one swap a level, or which of two is used would hang on their order.
        Assert.Equal(settings.Lists.Count, settings.Lists.Select(swap => new SwapStep(swap.FromForm(), swap.MinLevel)).Distinct().Count());
        Assert.Contains(settings.Remove, removal => removal.CreatureForm() == Rat && removal.FromLevel == 8);
        // From 11 every land list, road lists too, rolls the mythic list, for every spawner.
        Assert.All(LandLists, list =>
            Assert.All(Enumerable.Range(1, 50), reference => Assert.Equal(Mythic, ZoneLevels.ListFor(list, (uint)reference, 11, settings.Lists))));
        Assert.Equal(Mythic, settings.Refill.ListForm());
        Assert.Equal(10, settings.Refill.Tries);
        // Shores and deep water keep the game's crabs and slaughterfish in every zone.
        Assert.Equal(WaterLists.Order(), settings.KeepLists.Select(kept => Convert.ToUInt32(kept, 16)).Order());
        Assert.All(WaterLists, list => Assert.Equal(list, ZoneLevels.ListIn(new ZoneDefinition(), list, 1, 20, settings)));
        Assert.All(WaterLists, list => Assert.False(ZoneLevels.Removes(new ZoneDefinition(), MudCrab, list, 20, settings)));
    }

    // Valley, farmlands, plains, hills, mountains, snowy mountains, highlands, forest, forest mountain and swamp, then
    // their road lists.
    private static readonly uint[] LandLists =
    [
        0x343E1, 0x343DE, 0x343DC, 0x343E0, 0x343DF, 0x64F66, 0x343DB, 0x343DD, 0x343E2, 0x343DA,
        0xA31AB, 0xA31A1, 0xA31A8, 0xA31A5, 0xA31A6, 0xA31A7, 0xA31A4, 0xA31A2, 0xA31A3, 0xA31AA,
    ];

    // LL0WaterShallow* and LL0WaterDeep*.
    private static readonly uint[] WaterLists = [0x343AF, 0x343C8, 0x343C4, 0x343B0, 0x343AB, 0x343AE, 0x343AD, 0x343AC];

    private readonly record struct SwapStep(uint From, int MinLevel);

    [Fact]
    public void Our_guards_have_origins_of_their_own()
    {
        Assert.True(ZoneGuards.IsOurs(ZoneGuards.FirstOrigin));
        Assert.True(ZoneGuards.IsOurs(ZoneGuards.FirstOrigin + ZoneGuards.MostPatrols - 1));
        Assert.False(ZoneGuards.IsOurs(ZoneGuards.FirstOrigin + ZoneGuards.MostPatrols));
        Assert.False(ZoneGuards.IsOurs(CyrodiilRP.Common.Traders.TraderOrigin.FisherSpawnerRefId));
        Assert.False(ZoneGuards.IsOurs(0xFFFFFF00));
    }
}
