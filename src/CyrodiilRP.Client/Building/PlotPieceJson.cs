using System.Text.Json.Serialization;

namespace CyrodiilRP.Client.Building;

// The host turns reflection-based JSON off: the plot's pieces go to the page through this context.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(List<PlotPieceView>))]
internal sealed partial class PlotPieceJson : JsonSerializerContext;
