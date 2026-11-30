namespace CyrodiilRP.Server.Zones;

// Creatures the game placed by hand (the listed base forms) take these multipliers in a zone from this level on.
internal sealed class ZoneFixedStrength
{
    private HashSet<uint>? _forms;

    public int FromLevel { get; set; } = ZoneLevels.Minimum;
    public double Health { get; set; } = 1;
    public double Damage { get; set; } = 1;
    public List<string> Creatures { get; set; } = [];

    public bool Applies(uint baseForm, int zoneLevel) => zoneLevel >= FromLevel && Forms().Contains(baseForm);

    public bool IsValid() => FromLevel >= ZoneLevels.Minimum && double.IsFinite(Health) && Health > 0
        && double.IsFinite(Damage) && Damage > 0 && Creatures.All(creature => ZoneMap.TryParseFormId(creature, out _));

    private HashSet<uint> Forms() => _forms ??= Creatures
        .Select(creature => ZoneMap.TryParseFormId(creature, out var form) ? form : 0).Where(form => form != 0).ToHashSet();
}
