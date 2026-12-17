using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Server.Building;

// What a piece costs to build: the first of the rules it matches (CostRuleSettings), nothing when none does. A home's door
// marker is architect mode's own and costs nothing.
internal static class PieceCosts
{
    private const char Wildcard = '*';

    public static MaterialBill CostOf(Piece piece, PropSize? size, IReadOnlyList<CostRuleSettings> rules) =>
        !piece.HomeMarker && rules.FirstOrDefault(rule => Matches(rule, piece, size)) is { } rule ? MaterialBill.Of(rule.Cost) : MaterialBill.Empty;

    // A catalog prop's size by its longest side; a piece of the drawer has none.
    public static PropSize? SizeOf(Piece piece, PropCatalog? catalog) =>
        PropKeys.IsProp(piece.Key) && catalog is not null && catalog.Props.TryFind(piece.Key[PropKeys.Prefix.Length..], out var prop)
            ? PropIndex.SizeOf(prop.Size)
            : null;

    private static bool Matches(CostRuleSettings rule, Piece piece, PropSize? size) =>
        (rule.Pieces.Count == 0 || rule.Pieces.Any(key => KeyMatches(key, piece.Key)))
        && (rule.Words.Count == 0 || rule.Words.Any(word => WordsOf(piece.Name).Contains(word, StringComparer.OrdinalIgnoreCase)))
        && (rule.Category is not { } category || category == piece.Category)
        && (rule.Object is not { } kind || kind == piece.Object)
        && (rule.Size is not { } wanted || wanted == size);

    private static bool KeyMatches(string pattern, string key) =>
        pattern.EndsWith(Wildcard) ? key.StartsWith(pattern[..^1], StringComparison.Ordinal) : key == pattern;

    private static IEnumerable<string> WordsOf(string name) => name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Select(word => new string(word.Where(char.IsLetter).ToArray()));
}
