using CyrodiilRP.Data;
using CyrodiilRP.Server.Localization;

namespace CyrodiilRP.Server.Faction;

// The kinds of faction, their perks and their names, as players read them and as commands take them.
internal static class FactionCategories
{
    private const string Separator = ", ";

    private static readonly FactionPerks MerchantPerks = new(TradePermits: true);

    public static IReadOnlyList<FactionCategory> All { get; } = Enum.GetValues<FactionCategory>();

    // How the commands take them.
    public static string Typed => string.Join(Separator, All.Select(category => category.ToString().ToLowerInvariant()));

    public static FactionPerks FindPerks(FactionCategory category) => category switch
    {
        FactionCategory.Merchants => MerchantPerks,
        FactionCategory.Adventurers => FactionPerks.None,
        FactionCategory.Craftsmen => FactionPerks.None,
        FactionCategory.Wizards => FactionPerks.None,
        FactionCategory.Society => FactionPerks.None,
    };

    // The permissions a rank of this kind of faction may hold: every kind's own, and those its perks bring.
    public static bool Offers(FactionCategory category, FactionPermission permission) => permission switch
    {
        FactionPermission.Invite => true,
        FactionPermission.Kick => true,
        FactionPermission.Ranks => true,
        FactionPermission.Build => true,
        FactionPermission.Permits => FindPerks(category).TradePermits,
    };

    public static IReadOnlyList<FactionPermission> ListPermissions(FactionCategory category) =>
        Enum.GetValues<FactionPermission>().Where(permission => Offers(category, permission)).ToList();

    public static Phrase Name(FactionCategory category) => category switch
    {
        FactionCategory.Merchants => FactionText.CategoryMerchants,
        FactionCategory.Adventurers => FactionText.CategoryAdventurers,
        FactionCategory.Craftsmen => FactionText.CategoryCraftsmen,
        FactionCategory.Wizards => FactionText.CategoryWizards,
        FactionCategory.Society => FactionText.CategorySociety,
    };

    // A kind by its name in any letter case. Enum.TryParse also takes a number, so a kind is only ever a word.
    public static bool TryRead(string text, out FactionCategory category)
    {
        category = default;
        var word = text.Trim();
        return word.Length > 0 && word.All(char.IsAsciiLetter) && Enum.TryParse(word, ignoreCase: true, out category);
    }
}
