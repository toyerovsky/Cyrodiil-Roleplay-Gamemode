using CyrodiilRP.Data;
using CyrodiilRP.Server.Permits;

namespace CyrodiilRP.Tests.Permits;

public sealed class MerchantCitiesTests
{
    [Theory]
    [InlineData("ImperialCity", MerchantCity.ImperialCity)]
    [InlineData("imperialcity", MerchantCity.ImperialCity)]
    [InlineData(" Bravil ", MerchantCity.Bravil)]
    [InlineData("none", MerchantCity.None)]
    [InlineData("NONE", MerchantCity.None)]
    public void A_city_is_read_by_its_name_in_any_case_and_none_takes_the_charter_back(string text, MerchantCity expected)
    {
        Assert.True(MerchantCities.TryRead(text, out var city));
        Assert.Equal(expected, city);
    }

    [Theory]
    [InlineData("Kvatch")]
    [InlineData("Imperial City")]
    [InlineData("0")]
    [InlineData("3")]
    [InlineData("")]
    public void Anything_else_is_no_city(string text) => Assert.False(MerchantCities.TryRead(text, out _));

    [Fact]
    public void Every_city_has_its_name_and_none_has_none()
    {
        Assert.Equal(Enum.GetValues<MerchantCity>().Length - 1, MerchantCities.All.Count);
        Assert.Equal(MerchantCities.All.Count, MerchantCities.All.Select(city => MerchantCities.Name(city).Key).Distinct().Count());
        Assert.Throws<ArgumentOutOfRangeException>(() => MerchantCities.Name(MerchantCity.None));
    }
}
