using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Building;

// The search's chips of what a prop is. Read by name from the page.
[JsonConverter(typeof(JsonStringEnumConverter<PropKind>))]
internal enum PropKind
{
    Any,

    Furniture,

    Container,

    Door,

    Light,

    // The game's plants and trees.
    Plant,

    // Everything else: statics and activators, walls, rocks and clutter.
    Other,
}
