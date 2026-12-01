namespace CyrodiilRP.Server.Zones;

// A leveled creature list of the mode's own, which a zone names as its "list". Rolled from all levels, as the game's
// wilderness lists are: an entry is picked from those at or below the level, at most 8 below it.
internal sealed class ZoneOwnList
{
    // Form ids of the FF file are made while the game runs and never belong to a game file, so ours cannot be a
    // game list's.
    public const uint FirstId = 0xFF000000;

    public string Id { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public List<ZoneOwnListEntry> Entries { get; set; } = [];

    public uint FormId() => ZoneMap.TryParseFormId(Id, out var form) ? form : 0;

    public static bool IsOurs(uint list) => list >= FirstId;

    public int LowestLevel() => Entries.Min(entry => entry.Level);

    // An own list nests the game's lists only, so two of ours can never nest each other without end.
    public bool IsValid() => IsOurs(FormId()) && Entries.Count > 0 && Entries.All(entry => entry.IsValid() && !IsOurs(entry.FormId()));
}
