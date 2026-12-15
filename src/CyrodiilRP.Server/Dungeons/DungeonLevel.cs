using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Dungeons;

// One interior of a run's dungeon and the dimension its copy is in.
internal sealed record DungeonLevel(AreaId Area, DimensionId Dimension);
