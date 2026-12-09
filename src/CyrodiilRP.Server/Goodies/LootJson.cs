using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Goodies;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(LootCardView))]
internal sealed partial class LootJson : JsonSerializerContext;
