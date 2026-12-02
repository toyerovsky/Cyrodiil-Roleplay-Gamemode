namespace CyrodiilRP.Server;

// The auction house's terms for the sellers carrying one kind of permit.
internal sealed class AuctionTierSettings
{
    // Of the price a lot sells for.
    public int CutPercent { get; set; }

    // Open lots a character may have at once.
    public int MaxLots { get; set; }
}
