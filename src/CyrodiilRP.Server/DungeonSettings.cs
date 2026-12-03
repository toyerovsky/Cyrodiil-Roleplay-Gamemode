using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Server;

// A prototype without instances: one run per interior, shared by everyone inside (docs/features/dungeons.md).
internal sealed class DungeonSettings
{
    public bool Enabled { get; set; } = true;

    // Creature health and damage grow by this for each character of the run.
    public double HealthPerPlayer { get; set; } = 1.5;
    public double DamagePerPlayer { get; set; } = 1.5;

    // The damage never grows past this, however many are in the run.
    public double MostDamage { get; set; } = 2.5;

    // How long a character that dropped or died inside may come back to the same run.
    public int GraceSeconds { get; set; } = 300;

    // Interior cells by form id in hex that are no dungeon although they hold spawners.
    public List<string> Exclude { get; set; } = [];

    // True writes every loss of health between a player and a creature to the log, to see what the game reports.
    public bool LogHits { get; set; }

    private HashSet<uint>? _excluded;

    public bool Excludes(uint interior) => (_excluded ??= Exclude
        .Select(cell => ZoneMap.TryParseFormId(cell, out var form) ? form : 0).Where(form => form != 0).ToHashSet()).Contains(interior);

    public void RequireValid()
    {
        if (!double.IsFinite(HealthPerPlayer) || HealthPerPlayer <= 0 || !double.IsFinite(DamagePerPlayer) || DamagePerPlayer <= 0
            || !double.IsFinite(MostDamage) || MostDamage <= 0)
            throw new InvalidOperationException("Dungeon health, damage and the most damage must be positive numbers.");
        if (GraceSeconds < 0)
            throw new InvalidOperationException("Dungeon grace seconds cannot be negative.");
        if (Exclude.FirstOrDefault(cell => !ZoneMap.TryParseFormId(cell, out _)) is { } bad)
            throw new InvalidOperationException($"Dungeon exclusion '{bad}' needs an interior cell's form id in hex.");
    }
}
