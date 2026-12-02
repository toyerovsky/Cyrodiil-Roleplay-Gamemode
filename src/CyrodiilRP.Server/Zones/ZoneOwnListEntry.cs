namespace CyrodiilRP.Server.Zones;

// An entry of a list of the mode's own: a creature, or a leveled list it nests. "weight" repeats the entry, so it is
// picked that many times as often as an entry of weight 1.
internal sealed class ZoneOwnListEntry
{
    public const int MostWeight = 64;

    public string Note { get; set; } = string.Empty;
    public string Form { get; set; } = string.Empty;
    public int Level { get; set; } = ZoneLevels.Minimum;
    public int Weight { get; set; } = 1;

    // True when the form is a leveled list this one nests, false when it is a creature.
    public bool List { get; set; }

    public uint FormId() => ZoneMap.TryParseFormId(Form, out var form) ? form : 0;

    public bool IsValid() => FormId() != 0 && Level is >= ZoneLevels.Minimum and <= ushort.MaxValue && Weight is >= 1 and <= MostWeight;
}
