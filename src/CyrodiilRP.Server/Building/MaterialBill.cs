namespace CyrodiilRP.Server.Building;

// Building materials by their keys: what a piece costs, what was paid for one standing, or what moved between a pack and
// a plot. Kept by material key in order, each count 1 or more, and stored as "iron:1,plank:2".
internal sealed record MaterialBill
{
    private const char Separator = ',';
    private const char CountSeparator = ':';

    private MaterialBill(IReadOnlyList<MaterialAmount> amounts) => Amounts = amounts;

    public static MaterialBill Empty { get; } = new([]);

    public IReadOnlyList<MaterialAmount> Amounts { get; }

    public bool IsEmpty => Amounts.Count == 0;

    public static MaterialBill Of(IEnumerable<MaterialAmount> amounts) =>
        new(amounts.GroupBy(amount => amount.Material, StringComparer.Ordinal)
            .Select(group => new MaterialAmount(group.Key, group.Sum(amount => amount.Count)))
            .Where(amount => amount.Count > 0)
            .OrderBy(amount => amount.Material, StringComparer.Ordinal)
            .ToList());

    public static MaterialBill Of(IReadOnlyDictionary<string, int> counts) => Of(counts.Select(each => new MaterialAmount(each.Key, each.Value)));

    public MaterialBill Plus(MaterialBill other) => Of(Amounts.Concat(other.Amounts));

    // Half of each, rounded down: what a piece taken away gives back.
    public MaterialBill Half() => Of(Amounts.Select(amount => amount with { Count = amount.Count / 2 }));

    public int CountOf(string material) => Amounts.FirstOrDefault(amount => amount.Material == material)?.Count ?? 0;

    public string Format() => string.Join(Separator, Amounts.Select(amount => $"{amount.Material}{CountSeparator}{amount.Count}"));

    // What Format wrote: a stored bill that does not read is ours broken, never a guess.
    public static MaterialBill Parse(string stored)
    {
        if (stored.Length == 0)
            return Empty;

        var amounts = new List<MaterialAmount>();
        foreach (var part in stored.Split(Separator))
        {
            var at = part.IndexOf(CountSeparator);
            if (at < 1 || !int.TryParse(part.AsSpan(at + 1), out var count) || count < 1)
                throw new FormatException($"'{stored}' is no bill of building materials.");
            amounts.Add(new MaterialAmount(part[..at], count));
        }

        return Of(amounts);
    }

    public bool Equals(MaterialBill? other) => other is not null && Amounts.SequenceEqual(other.Amounts);

    public override int GetHashCode() => Amounts.Aggregate(0, (hash, amount) => HashCode.Combine(hash, amount));

    public override string ToString() => Format();
}
