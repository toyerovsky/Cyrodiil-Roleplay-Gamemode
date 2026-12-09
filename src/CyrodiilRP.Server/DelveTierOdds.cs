namespace CyrodiilRP.Server;

// How often a tier of delve chest falls in a zone, against the other tiers, and the table of delve.tables it rolls.
internal sealed record DelveTierOdds
{
    public int Weight { get; init; }

    public string Table { get; init; } = string.Empty;
}
