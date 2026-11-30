using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Building;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(PropFile))]
internal sealed partial class PropJson : JsonSerializerContext;
