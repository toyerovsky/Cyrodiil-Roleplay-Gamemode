namespace CyrodiilRP.Server;

// A zone's odds of each tier of delve chest, and the tables they roll.
internal sealed record DelveZoneTiers
{
    public DelveTierOdds Standard { get; init; } = new();

    public DelveTierOdds Epic { get; init; } = new();

    public DelveTierOdds Legendary { get; init; } = new();
}
