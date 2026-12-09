using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Tests.Goodies;

public sealed class LootRulesTests
{
    private static LootPrize Prize(string id, int count, GoodieRarity rarity) => new(id, id, count, rarity);

    [Fact]
    public void The_same_item_at_the_same_rarity_is_one_line_with_the_counts_added()
    {
        var merged = LootRules.Merge([Prize("Lockpick", 3, GoodieRarity.Common), Prize("Lockpick", 5, GoodieRarity.Common)]);

        Assert.Equal([Prize("Lockpick", 8, GoodieRarity.Common)], merged);
    }

    [Fact]
    public void The_same_item_at_another_rarity_stays_a_line_of_its_own()
    {
        var merged = LootRules.Merge([Prize("Gold001", 30, GoodieRarity.Common), Prize("Gold001", 900, GoodieRarity.Legendary)]);

        Assert.Equal([Prize("Gold001", 900, GoodieRarity.Legendary), Prize("Gold001", 30, GoodieRarity.Common)], merged);
    }

    [Fact]
    public void The_rarest_comes_first_then_by_name()
    {
        var merged = LootRules.Merge(
        [
            Prize("Torch02", 1, GoodieRarity.Common),
            Prize("LeatherBoots", 1, GoodieRarity.Rare),
            Prize("Lockpick", 4, GoodieRarity.Common),
            Prize("RepairHammer", 2, GoodieRarity.Uncommon),
        ]);

        Assert.Equal(["LeatherBoots", "RepairHammer", "Lockpick", "Torch02"], merged.Select(prize => prize.Id));
    }

    [Fact]
    public void The_best_rarity_sets_the_show()
    {
        Assert.Equal(GoodieRarity.Rare, LootRules.Best([Prize("a", 1, GoodieRarity.Common), Prize("b", 1, GoodieRarity.Rare)]));
        Assert.Equal(GoodieRarity.Common, LootRules.Best([Prize("a", 1, GoodieRarity.Common)]));
    }

    [Fact]
    public void Nothing_has_no_best() => Assert.Throws<ArgumentException>(() => LootRules.Best([]));
}
