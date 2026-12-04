using System.Text.Json;
using CyrodiilRP.Server.Admin;

namespace CyrodiilRP.Server.Zones;

// The people of the game's leveled lists by form id, from game-people.json (tools/generate-zone-people.py writes it
// from the catalog). The server's own templates carry neither race nor sex.
internal static class ZonePeople
{
    public const string Resource = "zone-game-people.json";

    public static IReadOnlyDictionary<uint, ZonePerson> Game { get; } = Load(EmbeddedData.Read(Resource));

    public static IReadOnlyDictionary<uint, ZonePerson> Load(string json) =>
        (JsonSerializer.Deserialize(json, ZoneListJson.Default.ListZonePerson) ?? throw new FormatException("The game's people are empty."))
            .ToDictionary(person => person.FormId());
}
