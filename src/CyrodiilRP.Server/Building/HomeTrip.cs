using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Building;

// A character's way into a home and out: the home's plot, its dimension, the interior's areas, the door piece they came in
// by (0 when they came back to the game inside), since when, on the monotonic clock, and where they stood outside going in,
// null when that is not known.
internal sealed record HomeTrip(long HomeId, DimensionId Dimension, IReadOnlySet<AreaId> Areas, HomeTripStage Stage, long DoorPieceId, long SinceMs,
    HomeSpot? Return);
