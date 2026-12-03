using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CyrodiilRP.Server.Zones;

internal sealed partial class ZoneDefinition
{
    public string Id { get; set; } = string.Empty;
    public Dictionary<string, string> Name { get; set; } = [];
    public int MinLevel { get; set; } = 1;
    public int MaxLevel { get; set; } = 1;

    // The zone's colour on the map (#rrggbb), which its name takes on entering. Empty leaves the name plain.
    public string Color { get; set; } = string.Empty;

    [JsonConverter(typeof(JsonStringEnumConverter<ZoneMode>))]
    public ZoneMode Mode { get; set; } = ZoneMode.Fixed;

    public List<int[][]> Shapes { get; set; } = [];
    public List<string> Areas { get; set; } = [];

    // Interior cells by form id in hex (e.g. "00096AC5"), for dungeons that have no Tamriel grid.
    public List<string> Interiors { get; set; } = [];
    public int[] Origin { get; set; } = [0, 0];
    public double Radius { get; set; } = 1;

    // False makes the zone safe: its spawners never roll and what they left there goes.
    public bool Spawns { get; set; } = true;

    // The game a safe zone still rolls (deer on the road), or null for none.
    public ZoneFauna? Fauna { get; set; }

    // False keeps every creature the game rolls and the game's own lists (no swaps), for a dungeon made harder by its multipliers instead.
    public bool RemoveWeak { get; set; } = true;

    // A leveled list of the mode's own (zones.ownLists) by its id: a spawner a swap would send to another list, or one
    // that rolls again, rolls this one instead.
    public string List { get; set; } = string.Empty;

    public uint ListForm() => ZoneMap.TryParseFormId(List, out var form) ? form : 0;

    private double? _npcHealth;
    private double? _npcDamage;
    public double NpcHealth { get => _npcHealth ?? BandStrength; set => _npcHealth = value; }
    public double NpcDamage { get => _npcDamage ?? BandStrength; set => _npcDamage = value; }
    private double BandStrength => MinLevel >= 18 ? 1.6 : MinLevel >= 14 ? 1.4 : MinLevel >= 11 ? 1.25 : MinLevel >= 8 ? 1.1 : 1;

    public bool HasValidColor() => Color.Length == 0 || HexColor().IsMatch(Color);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();

    public string Named(string locale) => Name.TryGetValue(locale, out var name) ? name : Name[Localization.Localizer.BaseLocale];
}
