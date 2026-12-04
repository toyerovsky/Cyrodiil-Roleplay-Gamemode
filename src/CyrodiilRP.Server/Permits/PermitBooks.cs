using CyrodiilRP.Server.Faction;
using CyrodiilRP.Server.Localization;
using OblivionMP.SDK.Common.Books;

namespace CyrodiilRP.Server.Permits;

// What a permit reads when it is opened: the terms it grants, in the base language, as one document reads the same to
// everyone who holds it, under its wax seal.
internal static class PermitBooks
{
    public static BookText Freelance(Localizer texts, AuctionTierSettings terms, int mercantile, BookPicture seal) => BookText.Of(
    [
        BookLine.Centered(Say(texts, PermitText.BookFreelanceTitle)),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookFreelanceGrant)),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookLots(terms.MaxLots))),
        BookLine.Left(Say(texts, PermitText.BookCut(terms.CutPercent))),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookFreelanceVoid(mercantile))),
        BookLine.Empty,
        BookLine.Centered(Say(texts, PermitText.BookFreelanceSeal)),
        BookLine.Of(seal, BookAlignment.Center),
    ]);

    public static BookText Guild(Localizer texts, FactionRecord faction, AuctionTierSettings terms, BookPicture seal) => BookText.Of(
    [
        BookLine.Centered(faction.Name + MerchantPermits.GuildNameSuffix),
        BookLine.Centered(Say(texts, PermitText.BookGuildChartered(MerchantCities.Name(faction.MerchantCity)))),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookGuildGrant(faction.Name))),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookLots(terms.MaxLots))),
        BookLine.Left(Say(texts, PermitText.BookCut(terms.CutPercent))),
        BookLine.Empty,
        BookLine.Left(Say(texts, PermitText.BookGuildVoid)),
        BookLine.Empty,
        BookLine.Centered(Say(texts, PermitText.BookGuildSeal(faction.Name))),
        BookLine.Of(seal, BookAlignment.Center),
    ]);

    private static string Say(Localizer texts, Phrase phrase) => texts.Get(Localizer.BaseLocale, phrase);
}
