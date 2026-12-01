using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Building;

// A plots row as the server keeps it. SharedWithFaction: the members of the owner's faction whose rank holds Build build
// on it too. ForSale: one nobody owns is bought at its sign, unless the staff keep it off sale.
internal sealed record PlotRecord(
    long Id,
    string Area,
    PlotBox Box,
    PlotKind Kind,
    int Price,
    int WeeklyTax,
    long? OwnerCharacterId,
    Vector3 SignPosition,
    float SignYaw,
    bool SharedWithFaction,
    bool ForSale)
{
    public AreaId AreaId => new(Area);
}
