using CyrodiilRP.Server.Zones;

namespace CyrodiilRP.Server;

internal sealed class ZoneSettings
{
    public bool Enabled { get; set; } = true;
    public double GroupHealthPerPlayer { get; set; } = 0.6;
    public List<ZoneListSwap> Lists { get; set; } = [];
    public List<ZoneRemoval> Remove { get; set; } = [];
    public List<string> KeepLists { get; set; } = [];
    public ZoneRefill Refill { get; set; } = new();
    public ZoneFixedStrength FixedStrength { get; set; } = new();
    public List<ZonePatrol> Patrols { get; set; } = [];
    public List<ZoneDefinition> Entries { get; set; } = [];

    private HashSet<uint>? _kept;

    // A kept list (shores, deep water) rolls the game's creatures in every zone: no swap, no removal.
    public bool Keeps(uint list) => (_kept ??= KeepLists
        .Select(kept => ZoneMap.TryParseFormId(kept, out var form) ? form : 0).Where(form => form != 0).ToHashSet()).Contains(list);

    public void RequireValid()
    {
        if (KeepLists.FirstOrDefault(kept => !ZoneMap.TryParseFormId(kept, out _)) is { } badKept)
            throw new InvalidOperationException($"Zone kept list '{badKept}' needs a form id in hex.");
        if (!Refill.IsValid())
            throw new InvalidOperationException($"Zone refill needs a list form id in hex and up to {ZoneRefill.MostTries} tries, or no tries.");
        if (!double.IsFinite(GroupHealthPerPlayer) || GroupHealthPerPlayer < 0)
            throw new InvalidOperationException("Zone group health is outside its allowed range.");
        if (Lists.FirstOrDefault(swap => !swap.IsValid()) is { } badSwap)
            throw new InvalidOperationException($"Zone list swap '{badSwap.Note}' needs two form ids in hex, a level and a share in (0, 1].");
        if (Remove.FirstOrDefault(removal => !removal.IsValid()) is { } badRemoval)
            throw new InvalidOperationException($"Zone removal '{badRemoval.Note}' needs a creature form id in hex and a level.");
        if (!FixedStrength.IsValid())
            throw new InvalidOperationException("Zone fixed strength needs a level, positive multipliers and creature form ids in hex.");
        if (Patrols.FirstOrDefault(patrol => !patrol.IsValid()) is { } badPatrol)
            throw new InvalidOperationException($"Zone patrol '{badPatrol.Note}' needs an NPC form id, a cell, a position, a radius and outfit form ids.");

        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var zone in Entries)
        {
            if (string.IsNullOrWhiteSpace(zone.Id) || !identifiers.Add(zone.Id)
                || !Enum.IsDefined(zone.Mode) || !HasValidLevels(zone)
                || !double.IsFinite(zone.NpcHealth) || zone.NpcHealth <= 0 || !double.IsFinite(zone.NpcDamage) || zone.NpcDamage <= 0
                || zone.Origin.Length != ZoneMap.Coordinates || !double.IsFinite(zone.Radius) || zone.Radius <= 0
                || !zone.Name.TryGetValue("en", out var english) || string.IsNullOrWhiteSpace(english)
                || !zone.Name.TryGetValue("pl", out var polish) || string.IsNullOrWhiteSpace(polish)
                || zone.Areas.Any(string.IsNullOrWhiteSpace)
                || zone.Interiors.Any(cell => !ZoneMap.TryParseFormId(cell, out _))
                // Interiors have no grid position, so a gradient cannot place them.
                || (zone.Interiors.Count > 0 && zone.Mode == ZoneMode.Gradient)
                || zone.Shapes.Any(shape => shape.Length < ZoneMap.FewestPoints || shape.Any(point => point.Length != ZoneMap.Coordinates)))
                throw new InvalidOperationException($"Zone '{zone.Id}' has an invalid id, name, mode, level range or shape.");
        }
    }

    private static bool HasValidLevels(ZoneDefinition zone) => zone.Mode switch
    {
        ZoneMode.Fixed or ZoneMode.Gradient => zone.MinLevel >= ZoneLevels.Minimum && zone.MaxLevel >= zone.MinLevel && zone.MaxLevel <= ushort.MaxValue,
        ZoneMode.ScalesAbove => zone.MinLevel is >= ZoneLevels.Minimum and <= ushort.MaxValue,
        ZoneMode.PartyLowest => true,
    };
}
