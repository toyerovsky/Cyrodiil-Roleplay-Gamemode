using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Faction;

// A faction in full, for the staff. Category: its kind. MerchantCity: None unless chartered as a merchant guild.
internal sealed record StaffFactionCardView(
    long Id,
    string Name,
    long FoundedAt,
    FactionCategory Category,
    MerchantCity MerchantCity,
    IReadOnlyList<StaffFactionRankView> Ranks,
    IReadOnlyList<StaffFactionMemberView> Members);
