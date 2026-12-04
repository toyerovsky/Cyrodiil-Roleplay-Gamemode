using CyrodiilRP.Data;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Permits;
using CyrodiilRP.Tests.Faction;
using CyrodiilRP.Tests.Fakes;
using OblivionMP.SDK.Common.Books;

namespace CyrodiilRP.Tests.Permits;

public sealed class PermitBooksTests
{
    private static readonly Localizer Texts = Localizer.LoadFolder(Path.Combine(AppContext.BaseDirectory, "locales"), new ListLogger());
    private static readonly BookPicture Seal = BookPicture.Named("emblem-restoration");

    [Fact]
    public void The_freelance_permit_reads_its_terms_and_the_line_it_is_void_below()
    {
        var book = PermitBooks.Freelance(Texts, new AuctionTierSettings { CutPercent = 3, MaxLots = 10 }, mercantile: 50, Seal);

        Assert.Equal(
        [
            "Imperial Trade Permit",
            "",
            "The Office of Imperial Commerce grants the bearer leave to trade at the auction houses of Cyrodiil.",
            "",
            "The bearer may keep 10 lots open at once.",
            "The house keeps 3 of every hundred gold a lot sells for.",
            "",
            "This permit is void the day its bearer's skill in trade falls below 50.",
            "",
            "By order of the Office of Imperial Commerce",
            "",
        ], book.Lines.Select(line => line.Text));
        Assert.Equal(BookAlignment.Center, book.Lines[0].Alignment);
        Assert.Equal(BookAlignment.Center, book.Lines[^2].Alignment);
        Assert.Equal(BookLine.Of(Seal, BookAlignment.Center), book.Lines[^1]);
        Assert.All(book.Lines.Skip(1).SkipLast(2), line => Assert.Equal(BookAlignment.Left, line.Alignment));
        Assert.Single(book.Lines, line => line.Picture is not null);
    }

    [Fact]
    public void A_guild_permit_reads_the_guild_its_city_and_the_guild_terms()
    {
        var guild = new Guild(FactionCategory.Merchants).Faction;
        guild.Charter(MerchantCity.Bruma);

        var book = PermitBooks.Guild(Texts, guild, new AuctionTierSettings { CutPercent = 2, MaxLots = 20 }, Seal);

        Assert.Equal(
        [
            "Fighters Guild Trade Permit",
            "Chartered in Bruma",
            "",
            "Fighters Guild vouches for the bearer at the auction houses of Cyrodiil.",
            "",
            "The bearer may keep 20 lots open at once.",
            "The house keeps 2 of every hundred gold a lot sells for.",
            "",
            "This permit is void should the guild lose its charter.",
            "",
            "Sealed by Fighters Guild",
            "",
        ], book.Lines.Select(line => line.Text));
        Assert.Equal([BookAlignment.Center, BookAlignment.Center], book.Lines.Take(2).Select(line => line.Alignment));
        Assert.Equal(BookAlignment.Center, book.Lines[^2].Alignment);
        Assert.Equal(BookLine.Of(Seal, BookAlignment.Center), book.Lines[^1]);
    }

    [Fact]
    public void A_guild_with_no_charter_has_no_permit_to_read()
    {
        var guild = new Guild(FactionCategory.Merchants).Faction;

        Assert.Throws<ArgumentOutOfRangeException>(() => PermitBooks.Guild(Texts, guild, new AuctionTierSettings { CutPercent = 2, MaxLots = 20 }, Seal));
    }
}
