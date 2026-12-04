namespace CyrodiilRP.Server.Zones;

// Every creature a spawner rolls gets a companion beside it, in a zone or outside one. "alone" names the creatures
// that get none, "pairs" the animals whose companion is one more of the same kind. Both are form ids in hex.
internal sealed class ZoneCompanionSettings
{
    public bool Enabled { get; set; } = true;
    public List<string> Alone { get; set; } = [];
    public List<string> Pairs { get; set; } = [];

    private HashSet<uint>? _alone;
    private HashSet<uint>? _pairs;

    public bool LeavesAlone(uint creature) => (_alone ??= Forms(Alone)).Contains(creature);

    public bool KeepsToItsKind(uint creature) => (_pairs ??= Forms(Pairs)).Contains(creature);

    public bool IsValid() => Alone.Concat(Pairs).All(creature => ZoneMap.TryParseFormId(creature, out _));

    private static HashSet<uint> Forms(List<string> creatures) =>
        creatures.Select(creature => ZoneMap.TryParseFormId(creature, out var form) ? form : 0).Where(form => form != 0).ToHashSet();
}
