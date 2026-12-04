using CyrodiilRP.Data;
using CyrodiilRP.Server.Faction;

namespace CyrodiilRP.Tests.Faction;

public sealed class FactionCategoriesTests
{
    [Fact]
    public void Only_a_merchants_guild_trades_and_offers_the_permits_permission()
    {
        foreach (var category in Enum.GetValues<FactionCategory>())
        {
            var trades = category == FactionCategory.Merchants;
            Assert.Equal(trades, FactionCategories.FindPerks(category).TradePermits);
            Assert.Equal(trades, FactionCategories.ListPermissions(category).Contains(FactionPermission.Permits));
            Assert.Contains(FactionPermission.Invite, FactionCategories.ListPermissions(category));
            Assert.Contains(FactionPermission.Kick, FactionCategories.ListPermissions(category));
            Assert.Contains(FactionPermission.Ranks, FactionCategories.ListPermissions(category));
        }
    }

    [Theory]
    [InlineData("merchants", FactionCategory.Merchants)]
    [InlineData("Wizards", FactionCategory.Wizards)]
    [InlineData(" society ", FactionCategory.Society)]
    public void A_kind_is_read_by_its_name_in_any_letter_case(string text, FactionCategory expected)
    {
        Assert.True(FactionCategories.TryRead(text, out var category));
        Assert.Equal(expected, category);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("3")]
    [InlineData("thieves")]
    [InlineData("merchants guild")]
    public void Anything_else_is_no_kind(string text)
    {
        Assert.False(FactionCategories.TryRead(text, out _));
    }

    [Fact]
    public void The_typed_kinds_are_the_command_words()
    {
        Assert.Equal("merchants, adventurers, craftsmen, wizards, society", FactionCategories.Typed);
    }
}
