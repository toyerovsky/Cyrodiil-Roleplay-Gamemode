using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Auction;

// The house's rules for the reader, so the window checks a lot as the server will: the cut and the most lots by the
// permit they carry (Tier, and City for a guild's).
internal sealed record AuctionTermsView(int FeePercent, int CutPercent, IReadOnlyList<int> Hours, int MaxLots, int MaxPrice, MerchantTier Tier, MerchantCity City);
