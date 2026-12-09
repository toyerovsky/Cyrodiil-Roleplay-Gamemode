using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Goodies;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<LootList>))]
internal sealed partial class LootListJson : JsonSerializerContext;
