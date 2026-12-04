using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Zones;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<ZoneCreatureList>))]
[JsonSerializable(typeof(List<ZonePerson>))]
internal sealed partial class ZoneListJson : JsonSerializerContext;
