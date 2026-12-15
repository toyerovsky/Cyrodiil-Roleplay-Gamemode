using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Dungeons;

// A character of a run, by the dimension of the run's entrance.
internal readonly record struct RunCharacter(DimensionId Run, Guid Character);
