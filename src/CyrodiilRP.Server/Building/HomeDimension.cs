using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Building;

// A home's live dimension and the interior's areas it covers.
internal sealed record HomeDimension(long HomeId, DimensionId Dimension, IReadOnlySet<AreaId> Areas);
