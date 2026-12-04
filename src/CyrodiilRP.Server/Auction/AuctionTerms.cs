using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Auction;

// What the house asks of one seller now, by the permit they carry, and the guild's city when it is a guild's.
internal sealed record AuctionTerms(MerchantTier Tier, MerchantCity City, int CutPercent, int MaxLots);
