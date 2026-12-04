using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Permits;

// The permit a seller carries, and the guild's city when it is a guild's.
internal sealed record MerchantStanding(MerchantTier Tier, MerchantCity City)
{
    public static MerchantStanding Free { get; } = new(MerchantTier.Free, MerchantCity.None);
}
