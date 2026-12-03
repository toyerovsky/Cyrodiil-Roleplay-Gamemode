namespace CyrodiilRP.Server.Zones;

// "share" of a safe zone's spawners of the lists in "from", picked by their reference, roll "list" with no twin.
internal sealed class ZoneFauna
{
    public string List { get; set; } = string.Empty;
    public List<string> From { get; set; } = [];
    public double Share { get; set; } = 1;

    private HashSet<uint>? _from;

    public uint ListForm() => ZoneMap.TryParseFormId(List, out var form) ? form : 0;

    public bool IsValid() => ListForm() != 0 && From.Count > 0 && From.All(list => ZoneMap.TryParseFormId(list, out _))
        && double.IsFinite(Share) && Share is > 0 and <= 1;

    // The save keeps the list a spawner held, so after a restart a spawner that rolled the game holds "list" itself.
    public bool Rolls(uint original, uint spawnerRefId) =>
        (original == ListForm() || (_from ??= From.Select(list => ZoneMap.TryParseFormId(list, out var form) ? form : 0).ToHashSet()).Contains(original))
        && ZoneLevels.Picks(spawnerRefId, Share);
}
