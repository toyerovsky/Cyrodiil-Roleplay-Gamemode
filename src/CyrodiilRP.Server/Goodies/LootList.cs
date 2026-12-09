namespace CyrodiilRP.Server.Goodies;

// One of the game's leveled item lists (loot-lists.json, which tools/generate-loot-lists.py writes from the catalog).
internal sealed record LootList(string EditorId, int ChanceNone, bool AllLevels, IReadOnlyList<LootListEntry> Entries);
