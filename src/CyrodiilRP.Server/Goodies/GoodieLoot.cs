using CyrodiilRP.Common.Goodies;
using System.Text.Json.Serialization;

namespace CyrodiilRP.Server.Goodies;

// One line of a loot table in server/config.json: an item of the catalogue by its id, a custom item as "custom:<key>"
// or one of the game's leveled item lists as "list:<editor id>", rolled at level, how many come, how often it falls
// compared with the other lines, and how rare it is shown.
internal sealed record GoodieLoot
{
    public string Item { get; init; } = string.Empty;

    public int Min { get; init; } = 1;

    public int Max { get; init; } = 1;

    public int Weight { get; init; } = 1;

    public int Level { get; init; } = 1;

    [JsonConverter(typeof(JsonStringEnumConverter<GoodieRarity>))]
    public GoodieRarity Rarity { get; init; } = GoodieRarity.Common;
}
