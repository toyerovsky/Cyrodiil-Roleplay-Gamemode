using System.Numerics;

namespace CyrodiilRP.Server.Building;

// The words of every prop of the catalog, for architect mode's search. Never changes once built, so any thread may search
// it.
internal sealed class PropIndex
{
    public const int PageSize = 48;
    public const int MostTextLength = 100;
    public const int MostWords = 8;

    private const int NameWeight = 3;
    private const int KeywordWeight = 2;
    private const int DescriptionWeight = 1;
    private const int WholeWordBonus = 1;

    // A description's one-letter words ("a") would match every prop.
    private const int LeastDescriptionWord = 2;

    private const float TinyCentimetres = 50f;
    private const float SmallCentimetres = 200f;
    private const float MediumCentimetres = 500f;

    // The props the game places most first: the order of a search without words, and of equal matches.
    private readonly CatalogProp[] _props;

    // Every word, in ordinal order so the words starting with a search's word stand together, and the props that have it.
    private readonly string[] _words;
    private readonly WordHit[][] _hits;

    public PropIndex(IEnumerable<CatalogProp> props)
    {
        _props = props.OrderByDescending(p => p.Placements).ThenBy(p => p.Key, StringComparer.Ordinal).ToArray();
        var words = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);
        for (var index = 0; index < _props.Length; index++)
        {
            var prop = _props[index];
            Add(words, index, NameWeight, [prop.Key, prop.EditorId.ToLowerInvariant(), .. Split(prop.Name), .. SplitName(prop.EditorId)]);
            Add(words, index, KeywordWeight, [.. prop.Keywords.SelectMany(Split), .. Split(prop.Category)]);
            Add(words, index, DescriptionWeight, Split(prop.Description).Where(word => word.Length >= LeastDescriptionWord));
        }

        _words = words.Keys.Order(StringComparer.Ordinal).ToArray();
        _hits = _words.Select(word => words[word].Select(hit => new WordHit(hit.Key, hit.Value)).ToArray()).ToArray();
    }

    public int Count => _props.Length;

    public static PropKind KindOf(PropType type) => type switch
    {
        PropType.Furniture => PropKind.Furniture,
        PropType.Container => PropKind.Container,
        PropType.Door => PropKind.Door,
        PropType.Light => PropKind.Light,
        PropType.Flora or PropType.Tree => PropKind.Plant,
        PropType.Static or PropType.Activator => PropKind.Other,
    };

    public static PropSize SizeOf(Vector3 size)
    {
        var longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (longest < TinyCentimetres)
            return PropSize.Tiny;
        if (longest < SmallCentimetres)
            return PropSize.Small;
        return longest < MediumCentimetres ? PropSize.Medium : PropSize.Large;
    }

    // Runs of letters and digits, in lower case.
    public static List<string> Split(string text)
    {
        var words = new List<string>();
        var start = -1;
        for (var at = 0; at <= text.Length; at++)
        {
            var inWord = at < text.Length && char.IsLetterOrDigit(text[at]);
            if (inWord && start < 0)
                start = at;
            else if (!inWord && start >= 0)
            {
                words.Add(text[start..at].ToLowerInvariant());
                start = -1;
            }
        }

        return words;
    }

    // A word of the search matches the start of a prop's word, and every word must match. Best first: a match in the name
    // over one in the keywords, over one in the description, then the props the game places most.
    public PropPage Find(PropQuery query)
    {
        var words = Split(query.Text).Take(MostWords).Distinct(StringComparer.Ordinal).ToList();
        var found = words.Count == 0 ? Enumerable.Range(0, _props.Length).Select(index => new Match(index, 0)) : MatchAll(words);
        var preset = query.Presets.Count == 0 ? null : InPresets(query.Presets);
        var shown = found.Where(match => (preset is null || preset[match.Prop]) && Fits(_props[match.Prop], query))
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Prop)
            .ToList();
        var first = Math.Clamp(query.First, 0, shown.Count);
        return new PropPage(shown.Count, first, shown.Skip(first).Take(PageSize).Select(match => _props[match.Prop]).ToList());
    }

    // The props any one of the presets finds: of its types and categories, with one of its words.
    private bool[] InPresets(IReadOnlyList<PropPreset> presets)
    {
        var shown = new bool[_props.Length];
        foreach (var preset in presets)
        {
            var words = Split(preset.Words);
            var worded = words.Count == 0 ? null : MatchAny(words);
            for (var prop = 0; prop < _props.Length; prop++)
            {
                if (!shown[prop] && (worded is null || worded[prop]) && preset.Holds(_props[prop]))
                    shown[prop] = true;
            }
        }

        return shown;
    }

    private bool[] MatchAny(List<string> words)
    {
        var matched = new bool[_props.Length];
        foreach (var word in words)
        {
            for (var at = FirstStartingWith(word); at < _words.Length && _words[at].StartsWith(word, StringComparison.Ordinal); at++)
            {
                foreach (var hit in _hits[at])
                    matched[hit.Prop] = true;
            }
        }

        return matched;
    }

    private IEnumerable<Match> MatchAll(List<string> words)
    {
        var scores = new int[_props.Length];
        var matched = new int[_props.Length];
        var best = new int[_props.Length];
        foreach (var word in words)
        {
            Array.Clear(best);
            for (var at = FirstStartingWith(word); at < _words.Length && _words[at].StartsWith(word, StringComparison.Ordinal); at++)
            {
                var bonus = _words[at].Length == word.Length ? WholeWordBonus : 0;
                foreach (var hit in _hits[at])
                    best[hit.Prop] = Math.Max(best[hit.Prop], hit.Weight + bonus);
            }

            for (var prop = 0; prop < best.Length; prop++)
            {
                if (best[prop] == 0)
                    continue;
                scores[prop] += best[prop];
                matched[prop]++;
            }
        }

        for (var prop = 0; prop < scores.Length; prop++)
        {
            if (matched[prop] == words.Count)
                yield return new Match(prop, scores[prop]);
        }
    }

    private int FirstStartingWith(string word)
    {
        var at = Array.BinarySearch(_words, word, StringComparer.Ordinal);
        return at >= 0 ? at : ~at;
    }

    private static bool Fits(CatalogProp prop, PropQuery query) =>
        (query.Kind == PropKind.Any || KindOf(prop.Type) == query.Kind) && (query.Size == PropSize.Any || SizeOf(prop.Size) == query.Size);

    // An editor id's words: LightsIronLampHangingShort400 is lights, iron, lamp, hanging, short and 400.
    private static IEnumerable<string> SplitName(string editorId)
    {
        var start = 0;
        for (var at = 1; at <= editorId.Length; at++)
        {
            if (at < editorId.Length && !StartsWord(editorId, at))
                continue;
            if (Split(editorId[start..at]) is [var word])
                yield return word;
            start = at;
        }
    }

    private static bool StartsWord(string text, int at)
    {
        var previous = text[at - 1];
        var current = text[at];
        return (char.IsUpper(current) && !char.IsUpper(previous))
            || (char.IsAsciiDigit(current) != char.IsAsciiDigit(previous))
            || (char.IsUpper(previous) && char.IsUpper(current) && at + 1 < text.Length && char.IsLower(text[at + 1]));
    }

    private static void Add(Dictionary<string, Dictionary<int, int>> words, int prop, int weight, IEnumerable<string> found)
    {
        foreach (var word in found)
        {
            if (!words.TryGetValue(word, out var props))
                words[word] = props = [];
            props[prop] = Math.Max(props.GetValueOrDefault(prop), weight);
        }
    }

    private readonly record struct WordHit(int Prop, int Weight);

    private readonly record struct Match(int Prop, int Score);
}
