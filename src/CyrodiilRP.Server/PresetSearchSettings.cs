using System.Text.Json.Serialization;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Server;

// A tab of the architect's drawer that lists, under its own pieces, the asset catalog's props a search finds: those of
// the record types (STAT, DOOR, FURN, ...; none for any), in the catalog's categories (a path such as architecture or
// clutter/lowerclass, with everything under it; none for any), with one of the words (empty for any). A tab listed more
// than once lists what any of its searches finds.
internal sealed class PresetSearchSettings
{
    [JsonConverter(typeof(JsonStringEnumConverter<PieceCategory>))]
    public PieceCategory Tab { get; set; } = PieceCategory.Decoration;

    public List<PropType> Types { get; set; } = [];

    public List<string> Categories { get; set; } = [];

    public string Words { get; set; } = string.Empty;

    public PropPreset ToPreset() => new(Types, Categories, Words);
}
