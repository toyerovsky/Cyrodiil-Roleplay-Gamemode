using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Tests.Goodies;

public sealed class GoodieSettingsTests
{
    private static GoodieSettings With(GoodieLoot loot) => new() { Loot = [loot] };

    private static GoodieLoot Valid => new() { Item = "Lockpick", Min = 1, Max = 3, Weight = 1, Rarity = GoodieRarity.Common };

    private static string Refusal(GoodieSettings settings) =>
        Assert.Throws<InvalidOperationException>(() => settings.RequireValid(ItemCatalog.Shipped)).Message;

    [Fact]
    public void The_shipped_table_names_only_items_the_catalogue_has() => new GoodieSettings().RequireValid(ItemCatalog.Shipped);

    [Fact]
    public void A_custom_item_is_taken_by_its_key() =>
        With(Valid with { Item = KnownItems.CustomPrefix + "hunger.water" }).RequireValid(ItemCatalog.Shipped);

    [Fact]
    public void An_item_the_catalogue_does_not_have_stops_the_mod() =>
        Assert.Contains("NoSuchItem", Refusal(With(Valid with { Item = "NoSuchItem" })));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_weight_of_nothing_stops_the_mod(int weight) =>
        Assert.Contains("weight", Refusal(With(Valid with { Weight = weight })));

    [Fact]
    public void A_count_below_one_or_a_most_below_the_least_stops_the_mod()
    {
        Assert.Contains("min", Refusal(With(Valid with { Min = 0 })));
        Assert.Contains("max", Refusal(With(Valid with { Min = 4, Max = 3 })));
    }

    [Fact]
    public void An_empty_table_stops_the_mod() => Assert.Contains("loot", Refusal(new GoodieSettings { Loot = [] }));

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void A_drop_chance_outside_zero_to_one_stops_the_mod(double chance) =>
        Assert.Contains("dropChance", Refusal(new GoodieSettings { DropChance = chance }));

    [Fact]
    public void A_blank_name_stops_the_mod() => Assert.Contains("name", Refusal(new GoodieSettings { Name = " " }));
}
