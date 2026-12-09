using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Tests.Goodies;

public sealed class GoodieRulesTests
{
    private static readonly GoodieLoot Bread = new() { Item = "Breadloaf", Min = 1, Max = 1, Weight = 1, Rarity = GoodieRarity.Common };
    private static readonly GoodieLoot Picks = new() { Item = "Lockpick", Min = 3, Max = 8, Weight = 2, Rarity = GoodieRarity.Uncommon };
    private static readonly GoodieLoot Sword = new() { Item = "WeapIronLongsword", Min = 1, Max = 1, Weight = 1, Rarity = GoodieRarity.Rare };

    private static readonly IReadOnlyList<GoodieLoot> Table = [Bread, Picks, Sword];

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.2499, 0)]
    [InlineData(0.25, 1)]
    [InlineData(0.7499, 1)]
    [InlineData(0.75, 2)]
    [InlineData(0.9999, 2)]
    public void A_roll_falls_on_each_loot_by_its_share_of_the_weight(double roll, int expected) =>
        Assert.Same(Table[expected], GoodieRules.Pick(Table, roll));

    [Fact]
    public void A_roll_outside_zero_to_one_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GoodieRules.Pick(Table, -0.01));
        Assert.Throws<ArgumentOutOfRangeException>(() => GoodieRules.Pick(Table, 1.0));
    }

    [Theory]
    [InlineData(0.0, 3)]
    [InlineData(0.5, 6)]
    [InlineData(0.9999, 8)]
    public void The_count_spans_the_loots_least_to_most(double roll, int expected) =>
        Assert.Equal(expected, GoodieRules.CountOf(Picks, roll));

    [Fact]
    public void A_roll_gives_the_picked_line_and_a_count_from_the_second_roll()
    {
        var rolls = new Queue<double>([0.5, 0.9999]);

        Assert.Equal(new GoodieCard(Picks, 8), GoodieRules.Roll(Table, rolls.Dequeue, LootLists.Shipped));
        Assert.Empty(rolls);
    }
}
