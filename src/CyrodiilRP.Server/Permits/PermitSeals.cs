using CyrodiilRP.Data;
using OblivionMP.SDK.Common.Books;
using OblivionMP.SDK.Serverside.Books;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Permits;

// The wax seals the permits' books end with, the auction pages' seal in the same colours (ui/scripts/bake-book-seals.py):
// the Imperial office's white, a guild's in its city's colour. Registered as book pictures as the mod starts, from the
// PNGs beside the server half.
[Service]
internal sealed partial class PermitSeals
{
    private const string FolderName = "seals";
    private const string NamePrefix = "cyrodiilrp-seal-";
    private const string FreelanceSeal = "freelance";
    private const int DrawnSize = 96;

    private readonly Dictionary<MerchantCity, BookPicture> _guilds = [];

    public PermitSeals(IBookPictures pictures)
    {
        var folder = Path.Combine(Path.GetDirectoryName(typeof(PermitSeals).Assembly.Location)!, FolderName);
        Freelance = Register(pictures, folder, FreelanceSeal);
        foreach (var city in Enum.GetValues<MerchantCity>())
            _guilds[city] = Register(pictures, folder, FileName(city));
    }

    public BookPicture Freelance { get; }

    public BookPicture Guild(MerchantCity city) => _guilds[city];

    // The file of a city's seal: its name in kebab case, "imperial-city" for ImperialCity
    public static string FileName(MerchantCity city) => city switch
    {
        MerchantCity.None => "none",
        MerchantCity.ImperialCity => "imperial-city",
        MerchantCity.Anvil => "anvil",
        MerchantCity.Bravil => "bravil",
        MerchantCity.Bruma => "bruma",
        MerchantCity.Cheydinhal => "cheydinhal",
        MerchantCity.Chorrol => "chorrol",
        MerchantCity.Leyawiin => "leyawiin",
        MerchantCity.Skingrad => "skingrad",
    };

    private static BookPicture Register(IBookPictures pictures, string folder, string seal)
    {
        var file = Path.Combine(folder, $"seal-{seal}.png");
        if (!File.Exists(file))
            throw new InvalidOperationException($"The permit seal {file} is missing: the mod ships it beside the server half.");

        return pictures.Register(NamePrefix + seal, File.ReadAllBytes(file), DrawnSize, DrawnSize);
    }
}
