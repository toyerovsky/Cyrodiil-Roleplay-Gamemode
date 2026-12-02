using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Faction;

// A faction as one of its members reads it. Category: its kind, and Offered the permissions its ranks may hold by it.
// Rank: the reader's own, by number. Grantable: the permissions the reader may give a rank or take from it. MerchantCity:
// None unless it is a chartered merchant guild. Every "can" is the server's own check, made again when the command runs.
internal sealed record FactionCardView(
    long Id,
    string Name,
    long FoundedAt,
    FactionCategory Category,
    MerchantCity MerchantCity,
    int Rank,
    bool CanInvite,
    bool CanAddRank,
    bool CanLeave,
    IReadOnlyList<FactionPermission> Offered,
    IReadOnlyList<FactionPermission> Grantable,
    IReadOnlyList<FactionRankView> Ranks,
    IReadOnlyList<FactionMemberView> Members);
