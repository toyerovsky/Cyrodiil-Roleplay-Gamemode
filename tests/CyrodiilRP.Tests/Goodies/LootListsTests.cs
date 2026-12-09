using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Tests.Goodies;

public sealed class LootListsTests
{
    private static readonly LootListEntryKind Item = LootListEntryKind.Item;
    private static readonly LootListEntryKind List = LootListEntryKind.List;

    // Highest only: Iron from 1, Steel from 4, Silver from 6. All levels: Iron from 1, Steel from 9, gold nested from 12.
    private static readonly IReadOnlyDictionary<string, LootList> Lists = new Dictionary<string, LootList>
    {
        ["Highest"] = new("Highest", 0, false,
        [
            new(1, 1, Item, "WeapIronDagger"), new(4, 1, Item, "WeapSteelDagger"), new(4, 1, Item, "WeapSteelMace"), new(6, 1, Item, "WeapSilverDagger"),
        ]),
        ["All"] = new("All", 0, true, [new(1, 1, Item, "WeapIronDagger"), new(9, 1, Item, "WeapSteelDagger"), new(12, 3, List, "Gold")]),
        ["Gold"] = new("Gold", 0, false, [new(1, 20, Item, "Gold001")]),
        ["Maybe"] = new("Maybe", 25, false, [new(1, 1, Item, "WeapIronDagger")]),
        ["Late"] = new("Late", 0, false, [new(5, 1, Item, "WeapIronDagger")]),
        ["Unknown"] = new("Unknown", 0, false, [new(1, 1, Item, "NoSuchItem")]),
    };

    private static Func<double> Rolls(params double[] rolls)
    {
        var queue = new Queue<double>(rolls);
        return queue.Dequeue;
    }

    [Theory]
    [InlineData(3, 0.0, "WeapIronDagger")]
    [InlineData(5, 0.0, "WeapSteelDagger")]
    [InlineData(5, 0.99, "WeapSteelMace")]
    [InlineData(30, 0.5, "WeapSilverDagger")]
    public void A_list_without_all_levels_rolls_its_highest_entries_at_or_below_the_level(int level, double roll, string item) =>
        Assert.Equal(new LootDraw(item, 1), LootLists.Draw(Lists, "Highest", level, Rolls(roll)));

    [Fact]
    public void A_list_with_all_levels_rolls_every_entry_reached_and_at_most_eight_below_the_highest()
    {
        Assert.Equal(["WeapIronDagger", "WeapSteelDagger"], LootLists.ItemsOf(Lists, "All", 10).Order());
        Assert.Equal(["Gold001", "WeapSteelDagger"], LootLists.ItemsOf(Lists, "All", 12).Order());
    }

    [Fact]
    public void A_nested_list_gives_its_count_times_the_entrys() =>
        Assert.Equal(new LootDraw("Gold001", 60), LootLists.Draw(Lists, "All", 12, Rolls(0.99, 0.0)));

    [Fact]
    public void A_list_that_may_give_nothing_never_rolls()
    {
        Assert.False(LootLists.AlwaysGives(Lists, "Maybe", 10));
        Assert.Throws<InvalidOperationException>(() => LootLists.Draw(Lists, "Maybe", 10, Rolls(0.0)));
    }

    [Fact]
    public void A_list_with_nothing_at_the_level_gives_nothing()
    {
        Assert.False(LootLists.AlwaysGives(Lists, "Late", 4));
        Assert.True(LootLists.AlwaysGives(Lists, "Late", 5));
        Assert.False(LootLists.AlwaysGives(Lists, "NoSuchList", 5));
    }

    [Fact]
    public void A_table_line_naming_a_list_gives_what_the_list_rolls_times_its_count()
    {
        GoodieLoot[] table = [new() { Item = LootLists.Prefix + "All", Min = 2, Max = 2, Weight = 1, Level = 12, Rarity = GoodieRarity.Rare }];

        var card = GoodieRules.Roll(table, Rolls(0.0, 0.0, 0.99, 0.0), Lists);

        Assert.Equal("Gold001", card.Loot.Item);
        Assert.Equal(120, card.Count);
        Assert.Equal(GoodieRarity.Rare, card.Loot.Rarity);
    }

    [Theory]
    [InlineData("list:NoSuchList", 1, "NoSuchList")]
    [InlineData("list:Maybe", 1, "may give nothing")]
    [InlineData("list:Late", 4, "may give nothing")]
    [InlineData("list:Unknown", 1, "NoSuchItem")]
    [InlineData("list:Highest", 0, "level 0")]
    [InlineData("list:Highest", 51, "level 51")]
    public void A_wrong_list_line_stops_the_mod(string item, int level, string said)
    {
        GoodieLoot[] table = [new() { Item = item, Level = level }];

        var refusal = Assert.Throws<InvalidOperationException>(() => LootTableRules.RequireValid("delve.tables.test", table, ItemCatalog.Shipped, Lists));
        Assert.Contains(said, refusal.Message);
    }

    [Fact]
    public void The_shipped_lists_load_and_every_item_they_give_is_in_the_catalogue()
    {
        var known = ItemCatalog.Shipped.All.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(LootLists.Shipped);
        foreach (var name in LootLists.Shipped.Keys)
            Assert.All(LootLists.ItemsOf(LootLists.Shipped, name, LootTableRules.MostLevel), item => Assert.Contains(item, known));
    }
}
