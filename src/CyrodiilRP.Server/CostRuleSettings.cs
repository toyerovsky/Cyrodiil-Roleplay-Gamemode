using System.Text.Json.Serialization;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Server;

// What a piece costs, for the pieces it matches: the first rule (BuildingSettings.CostRules) that every set field of
// matches. Pieces: keys, or a key's start ending in '*'. Words: a word of the piece's name, any case. Size: a catalog prop's
// size; a piece of the drawer has none and matches no rule that names one. Cost: a count by material key.
internal sealed class CostRuleSettings
{
    public List<string> Pieces { get; set; } = [];

    public List<string> Words { get; set; } = [];

    [JsonConverter(typeof(JsonStringEnumConverter<PieceCategory>))]
    public PieceCategory? Category { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<PieceObject>))]
    public PieceObject? Object { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<PropSize>))]
    public PropSize? Size { get; set; }

    public Dictionary<string, int> Cost { get; set; } = [];
}
