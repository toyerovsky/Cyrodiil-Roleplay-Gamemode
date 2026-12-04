namespace CyrodiilRP.Server.Faction;

// What a kind of faction gets that others do not. TradePermits: the staff may charter it as a merchants' guild of a
// city, and its ranks hand out the guild's trade permit. Each new perk is a field here, set per kind in
// FactionCategories.FindPerks.
internal sealed record FactionPerks(bool TradePermits)
{
    public static FactionPerks None { get; } = new(TradePermits: false);
}
