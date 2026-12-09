namespace CyrodiilRP.Server.Goodies;

// One entry of a leveled item list: an item of the catalogue or another list by its editor id, the lowest level it is
// picked at and how many it gives.
internal sealed record LootListEntry(int Level, int Count, LootListEntryKind Kind, string Form);
