using System.Text.Json;
using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Tests.Dungeons;

public sealed class DelveSettingsTests
{
    private static string Refusal(DelveSettings settings) =>
        Assert.Throws<InvalidOperationException>(() => settings.RequireValid(ItemCatalog.Shipped)).Message;

    private static IEnumerable<string> ShippedZones()
    {
        var shipped = File.ReadAllText(Path.Combine(Fakes.Repository.Root, "src", "CyrodiilRP.Server", "config.json"));
        using var config = JsonDocument.Parse(shipped, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        return config.RootElement.GetProperty("zones").GetProperty("entries").EnumerateArray().Select(zone => zone.GetProperty("id").GetString()!).ToList();
    }

    private static DelveZoneTiers Odds(string standard, string epic, string legendary) => new()
    {
        Standard = new DelveTierOdds { Weight = 80, Table = standard },
        Epic = new DelveTierOdds { Weight = 17, Table = epic },
        Legendary = new DelveTierOdds { Weight = 3, Table = legendary },
    };

    [Fact]
    public void The_shipped_defaults_are_valid() => new DelveSettings().RequireValid(ItemCatalog.Shipped);

    [Fact]
    public void The_shipped_odds_grow_better_with_the_zones_level()
    {
        var settings = new DelveSettings();
        Assert.True(settings.OddsFor("gold-coast").Legendary.Weight > settings.OddsFor("great-forest").Legendary.Weight);
        Assert.True(settings.OddsFor("great-forest").Legendary.Weight > settings.OddsFor("heartlands").Legendary.Weight);
    }

    [Fact]
    public void Each_band_of_zone_levels_has_odds_of_its_own()
    {
        var settings = new DelveSettings();
        string[] bands = ["heartlands", "nibenay", "great-forest", "kvatch", "gold-coast"];

        var legendary = bands.Select(zone => settings.OddsFor(zone).Legendary.Weight).ToList();
        Assert.Equal(legendary.Order().ToList(), legendary);
        Assert.Equal(bands.Length, legendary.Distinct().Count());
        Assert.Equal(bands.Length, bands.Select(zone => settings.OddsFor(zone).Standard.Table).Distinct().Count());
    }

    [Fact]
    public void A_fallback_zone_takes_its_regions_odds()
    {
        var settings = new DelveSettings();

        Assert.Same(settings.OddsFor("blackwood"), settings.OddsFor("blackwood-fallback"));
        Assert.Same(settings.OddsFor(DelveSettings.DefaultZone), settings.OddsFor("nowhere-fallback"));
        Assert.Same(settings.OddsFor(DelveSettings.DefaultZone), settings.OddsFor(null));
    }

    // The party-levelled Oblivion planes hold no dungeon runs, so they take the default.
    [Fact]
    public void Every_zone_of_the_shipped_config_has_odds_but_oblivion()
    {
        var settings = new DelveSettings();
        var zones = ShippedZones().Select(zone => zone.EndsWith(DelveSettings.FallbackSuffix, StringComparison.Ordinal) ? zone[..^DelveSettings.FallbackSuffix.Length] : zone);

        Assert.Equal(["oblivion"], zones.Distinct().Where(zone => !settings.Zones.ContainsKey(zone)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Prizes_each_out_of_one_to_ten_stops_the_mod(int prizes) =>
        Assert.Contains("delve.prizesEach", Refusal(new DelveSettings { PrizesEach = prizes }));

    [Fact]
    public void A_blank_token_name_stops_the_mod() => Assert.Contains("delve.tokenName", Refusal(new DelveSettings { TokenName = " " }));

    [Fact]
    public void Odds_without_a_default_zone_stop_the_mod() =>
        Assert.Contains("delve.zones", Refusal(new DelveSettings { Zones = new() { ["heartlands"] = Odds("low-standard", "low-epic", "low-legendary") } }));

    [Fact]
    public void A_tier_naming_a_table_that_is_not_there_stops_the_mod() =>
        Assert.Contains("missing", Refusal(new DelveSettings { Zones = new() { [DelveSettings.DefaultZone] = Odds("low-standard", "missing", "low-legendary") } }));

    [Fact]
    public void Odds_that_add_up_to_nothing_stop_the_mod()
    {
        var none = new DelveZoneTiers
        {
            Standard = new DelveTierOdds { Weight = 0, Table = "standard" },
            Epic = new DelveTierOdds { Weight = 0, Table = "epic" },
            Legendary = new DelveTierOdds { Weight = 0, Table = "legendary" },
        };

        Assert.Contains("delve.zones", Refusal(new DelveSettings { Zones = new() { [DelveSettings.DefaultZone] = none } }));
    }

    [Fact]
    public void A_table_line_naming_an_item_the_catalogue_lacks_stops_the_mod()
    {
        var settings = new DelveSettings();
        settings.Tables["low-standard"] = [new GoodieLoot { Item = "NoSuchItem", Min = 1, Max = 1, Weight = 1, Rarity = GoodieRarity.Common }];

        Assert.Contains("NoSuchItem", Refusal(settings));
    }
}
