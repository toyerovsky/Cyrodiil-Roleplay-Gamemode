using CyrodiilRP.Data;
using CyrodiilRP.Server;

namespace CyrodiilRP.Tests.Auction;

public sealed class AuctionSettingsTests
{
    [Fact]
    public void The_defaults_hold() => new AuctionSettings().Check();

    [Theory]
    [InlineData(nameof(AuctionSettings.ListingFeePercent), AuctionSettings.MostPercent + 1)]
    [InlineData(nameof(AuctionSettings.ListingFeePercent), -1)]
    [InlineData(nameof(AuctionSettings.CutPercent), AuctionSettings.MostPercent + 1)]
    [InlineData(nameof(AuctionSettings.BidStepPercent), -1)]
    [InlineData(nameof(AuctionSettings.MaxLots), 0)]
    [InlineData(nameof(AuctionSettings.MaxLots), AuctionSettings.MostLots + 1)]
    [InlineData(nameof(AuctionSettings.ExtendMinutes), -1)]
    [InlineData(nameof(AuctionSettings.ExtendMinutes), AuctionSettings.MostExtendMinutes + 1)]
    public void A_number_out_of_its_range_stops_the_mod(string name, int value)
    {
        var settings = new AuctionSettings();
        typeof(AuctionSettings).GetProperty(name)!.SetValue(settings, value);

        Assert.Throws<InvalidOperationException>(settings.Check);
    }

    [Fact]
    public void A_permit_gives_the_terms_of_its_tier_and_a_guild_its_city()
    {
        var settings = new AuctionSettings();

        Assert.Equal(new CyrodiilRP.Server.Auction.AuctionTerms(MerchantTier.Free, MerchantCity.None, 5, 3), settings.FindTerms(MerchantTier.Free, MerchantCity.Anvil));
        Assert.Equal(new CyrodiilRP.Server.Auction.AuctionTerms(MerchantTier.Freelance, MerchantCity.None, 3, 10), settings.FindTerms(MerchantTier.Freelance, MerchantCity.None));
        Assert.Equal(new CyrodiilRP.Server.Auction.AuctionTerms(MerchantTier.Guild, MerchantCity.Anvil, 2, 20), settings.FindTerms(MerchantTier.Guild, MerchantCity.Anvil));
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(AuctionSettings.MostPercent + 1, 10)]
    [InlineData(3, 0)]
    [InlineData(3, AuctionSettings.MostLots + 1)]
    public void A_tier_out_of_its_range_stops_the_mod(int cutPercent, int maxLots)
    {
        Assert.Throws<InvalidOperationException>(new AuctionSettings { Freelance = new AuctionTierSettings { CutPercent = cutPercent, MaxLots = maxLots } }.Check);
        Assert.Throws<InvalidOperationException>(new AuctionSettings { Guild = new AuctionTierSettings { CutPercent = cutPercent, MaxLots = maxLots } }.Check);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { AuctionSettings.MostHours + 1 })]
    [InlineData(new[] { 24, 24 })]
    public void Lengths_that_are_none_out_of_range_or_twice_stop_the_mod(int[] hours)
    {
        Assert.Throws<InvalidOperationException>(new AuctionSettings { DurationHours = [.. hours] }.Check);
    }
}
