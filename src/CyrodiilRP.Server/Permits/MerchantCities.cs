using CyrodiilRP.Data;
using CyrodiilRP.Server.Localization;

namespace CyrodiilRP.Server.Permits;

// The cities a merchant guild is chartered in, as players read them and as the staff type them.
internal static class MerchantCities
{
    public const string NoneWord = "none";

    private const string Separator = ", ";

    public static IReadOnlyList<MerchantCity> All { get; } = Enum.GetValues<MerchantCity>().Where(city => city != MerchantCity.None).ToArray();

    // How the staff type them: the names the commands take.
    public static string Typed => string.Join(Separator, All);

    public static Phrase Name(MerchantCity city) => city switch
    {
        MerchantCity.ImperialCity => PermitText.CityImperialCity,
        MerchantCity.Anvil => PermitText.CityAnvil,
        MerchantCity.Bravil => PermitText.CityBravil,
        MerchantCity.Bruma => PermitText.CityBruma,
        MerchantCity.Cheydinhal => PermitText.CityCheydinhal,
        MerchantCity.Chorrol => PermitText.CityChorrol,
        MerchantCity.Leyawiin => PermitText.CityLeyawiin,
        MerchantCity.Skingrad => PermitText.CitySkingrad,
        MerchantCity.None => throw new ArgumentOutOfRangeException(nameof(city), city, "A faction with no charter has no city to name."),
    };

    // A city by its name in any letter case, or None for "none". False for anything else.
    public static bool TryRead(string text, out MerchantCity city)
    {
        city = MerchantCity.None;
        var word = text.Trim();
        if (word.Equals(NoneWord, StringComparison.OrdinalIgnoreCase))
            return true;

        // Enum.TryParse also takes a number, so a city is only ever a word.
        return word.Length > 0 && word.All(char.IsAsciiLetter)
            && Enum.TryParse(word, ignoreCase: true, out city) && city != MerchantCity.None;
    }
}
