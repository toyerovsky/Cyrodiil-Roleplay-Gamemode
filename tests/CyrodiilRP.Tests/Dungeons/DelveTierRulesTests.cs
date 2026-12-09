using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Dungeons;

namespace CyrodiilRP.Tests.Dungeons;

public sealed class DelveTierRulesTests
{
    [Theory]
    [InlineData("Standard", 3)]
    [InlineData("Epic", 4)]
    [InlineData("Legendary", 5)]
    public void A_share_holds_more_prizes_the_higher_the_tier(string tier, int prizes) =>
        Assert.Equal(prizes, DelveTierRules.PrizesOf(3, Enum.Parse<DelveTier>(tier)));

    private static readonly DelveZoneTiers Odds = new()
    {
        Standard = new DelveTierOdds { Weight = 70, Table = "s" },
        Epic = new DelveTierOdds { Weight = 20, Table = "e" },
        Legendary = new DelveTierOdds { Weight = 10, Table = "l" },
    };

    [Theory]
    [InlineData(0.0, DelveTier.Standard)]
    [InlineData(0.6999, DelveTier.Standard)]
    [InlineData(0.70, DelveTier.Epic)]
    [InlineData(0.8999, DelveTier.Epic)]
    [InlineData(0.90, DelveTier.Legendary)]
    [InlineData(0.9999, DelveTier.Legendary)]
    public void A_roll_falls_on_each_tier_by_its_share_of_the_weight(double roll, DelveTier expected) =>
        Assert.Equal(expected, DelveTierRules.Pick(Odds, roll));

    [Fact]
    public void A_tier_of_no_weight_never_falls()
    {
        var noEpic = Odds with { Epic = new DelveTierOdds { Weight = 0, Table = "e" } };

        Assert.Equal(DelveTier.Standard, DelveTierRules.Pick(noEpic, 0.8749));
        Assert.Equal(DelveTier.Legendary, DelveTierRules.Pick(noEpic, 0.8751));
    }

    [Fact]
    public void A_roll_outside_zero_to_one_is_refused() => Assert.Throws<ArgumentOutOfRangeException>(() => DelveTierRules.Pick(Odds, 1.0));

    [Fact]
    public void The_run_belongs_to_the_zone_most_of_its_characters_came_from()
    {
        Assert.Equal("great-forest", DelveTierRules.ZoneOf(["heartlands", "great-forest", "great-forest", null]));
        Assert.Equal("heartlands", DelveTierRules.ZoneOf(["heartlands"]));
    }

    [Fact]
    public void A_run_whose_characters_came_from_no_zone_has_none() => Assert.Null(DelveTierRules.ZoneOf([null, null]));

    [Fact]
    public void A_tie_goes_to_the_zone_named_first()
    {
        Assert.Equal("kvatch", DelveTierRules.ZoneOf(["kvatch", "west-weald"]));
        Assert.Equal("west-weald", DelveTierRules.ZoneOf(["west-weald", "kvatch"]));
    }

    [Fact]
    public void A_zone_without_odds_of_its_own_takes_the_default()
    {
        var settings = new DelveSettings();

        Assert.Same(settings.Zones[DelveSettings.DefaultZone], settings.OddsFor(null));
        Assert.Same(settings.Zones[DelveSettings.DefaultZone], settings.OddsFor("oblivion"));
        Assert.Same(settings.Zones["gold-coast"], settings.OddsFor("gold-coast"));
    }
}
