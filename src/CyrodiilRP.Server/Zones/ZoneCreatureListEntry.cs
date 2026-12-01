namespace CyrodiilRP.Server.Zones;

// One entry of a leveled creature list: the form in hex, the lowest level it is picked at and how many it gives.
internal sealed record ZoneCreatureListEntry(int Level, int Count, string Form, ZoneListEntryKind Kind)
{
    public uint FormId() => ZoneMap.TryParseFormId(Form, out var form) ? form : 0;
}
