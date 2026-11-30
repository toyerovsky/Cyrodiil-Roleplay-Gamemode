using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Building;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ArchitectView))]
[JsonSerializable(typeof(ArchitectPieceView))]
[JsonSerializable(typeof(PlotForm))]
[JsonSerializable(typeof(ArchitectPropQuery))]
[JsonSerializable(typeof(ArchitectFoundView))]
internal sealed partial class ArchitectJson : JsonSerializerContext;
