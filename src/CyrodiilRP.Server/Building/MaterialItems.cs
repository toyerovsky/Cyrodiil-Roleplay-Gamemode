using System.Globalization;

namespace CyrodiilRP.Server.Building;

// An item of a building material as the config names it: a game item "0x0001234A" or a mod's custom item "custom:<key>".
internal static class MaterialItems
{
    public const string CustomPrefix = "custom:";
    private const string HexPrefix = "0x";

    public static bool IsItem(string item) => IsCustom(item, out _) || IsForm(item, out _);

    public static bool IsCustom(string item, out string key)
    {
        key = item.StartsWith(CustomPrefix, StringComparison.Ordinal) ? item[CustomPrefix.Length..] : string.Empty;
        return key.Length > 0;
    }

    public static bool IsForm(string item, out uint form)
    {
        form = 0;
        return item.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(item.AsSpan(HexPrefix.Length), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out form) && form != 0;
    }
}
