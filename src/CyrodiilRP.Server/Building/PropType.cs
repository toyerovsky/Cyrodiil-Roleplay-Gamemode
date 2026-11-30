using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Building;

// The game's record a prop of the catalog is, by the record's signature in props.json.
[JsonConverter(typeof(JsonStringEnumConverter<PropType>))]
internal enum PropType
{
    [JsonStringEnumMemberName("STAT")]
    Static,

    [JsonStringEnumMemberName("ACTI")]
    Activator,

    [JsonStringEnumMemberName("CONT")]
    Container,

    [JsonStringEnumMemberName("DOOR")]
    Door,

    [JsonStringEnumMemberName("FURN")]
    Furniture,

    [JsonStringEnumMemberName("LIGH")]
    Light,

    [JsonStringEnumMemberName("FLOR")]
    Flora,

    [JsonStringEnumMemberName("TREE")]
    Tree,
}
