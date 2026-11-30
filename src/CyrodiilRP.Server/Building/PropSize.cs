using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Building;

// The search's chips of how big a prop is, by its longest side (PropCatalog.SizeOf). Read by name from the page.
[JsonConverter(typeof(JsonStringEnumConverter<PropSize>))]
internal enum PropSize
{
    Any,

    // Under 50 cm: clutter.
    Tiny,

    // 50 cm to 2 m: furniture.
    Small,

    // 2 to 5 m.
    Medium,

    // Over 5 m: buildings, rocks, trees.
    Large,
}
