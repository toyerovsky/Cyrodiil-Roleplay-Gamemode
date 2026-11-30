namespace CyrodiilRP.Common.Building;

// The keys of the asset catalog's props, as architect mode's search finds them: never a key of the drawer's own pieces.
public static class PropKeys
{
    public const string Prefix = "prop.";

    public static bool IsProp(string key) => key.StartsWith(Prefix, StringComparison.Ordinal);

    public static string Of(string catalogKey) => Prefix + catalogKey;
}
