namespace CyrodiilRP.Server.Zones;

// A leveled creature list as the server rolls it: one of the game's (game-lists.json) or one of the mode's own.
internal sealed record ZoneCreatureList(string Id, string EditorId, int ChanceNone, bool AllLevels, bool EachCount, IReadOnlyList<ZoneCreatureListEntry> Entries)
{
    public uint FormId() => ZoneMap.TryParseFormId(Id, out var form) ? form : 0;
}
