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
    public List<ZoneOwnList> OwnLists { get; set; } = [];

    // The server learns a leveled list only when a client reports it from a loaded cell. True makes the mode create
    // the lists its zones roll (game-lists.json and ownLists) itself.
    public bool RegisterLists { get; set; } = true;
    public ZoneCompanionSettings Companions { get; set; } = new();

    // A spawner whose creatures all lie dead rolls again this many seconds later, and the dead go then. 0 leaves it
    // to the cell's reset.
    public int RespawnSeconds { get; set; } = 240;
    public ZoneFixedStrength FixedStrength { get; set; } = new();
    public List<ZonePatrol> Patrols { get; set; } = [];

    // Where a character comes back after dying: the nearest of these in a zone that begins at or below its level.
    public List<ZoneSafePlace> SafePlaces { get; set; } = [];

    // The note of the one safe place everybody comes back at, whatever the level and the place of death. Empty: the
    // nearest by level.
    public string FixedSafePlace { get; set; } = string.Empty;
    public List<ZoneDefinition> Entries { get; set; } = [];

    private HashSet<uint>? _kept;
    private HashSet<uint>? _swapped;
    private HashSet<uint>? _from;

    // A kept list (shores, deep water) rolls the game's creatures in every zone: no swap, no removal.
    public bool Keeps(uint list) => (_kept ??= KeepLists
        .Select(kept => ZoneMap.TryParseFormId(kept, out var form) ? form : 0).Where(form => form != 0).ToHashSet()).Contains(list);

    // A list the zones themselves put on a spawner: a swap's target, the refill list or one of our own. The save keeps
    // the list a spawner held, so after a restart such a list is what a swapped spawner starts with.
    // A list a swap names as its "from": one of the game's wilderness and road lists.
    public bool Swaps(uint list) => (_from ??= Lists.Select(swap => swap.FromForm()).Where(form => form != 0).ToHashSet()).Contains(list);

    public bool PutsOn(uint list) => (_swapped ??= Lists.Select(swap => swap.ToForm()).Append(Refill.ListForm())
        .Concat(OwnLists.Select(own => own.FormId())).Where(form => form != 0).ToHashSet()).Contains(list);

    public void RequireValid()
    {
        if (KeepLists.FirstOrDefault(kept => !ZoneMap.TryParseFormId(kept, out _)) is { } badKept)
            throw new InvalidOperationException($"Zone kept list '{badKept}' needs a form id in hex.");
        if (!Companions.IsValid())
            throw new InvalidOperationException("Zone companions need form ids in hex in \"alone\" and \"pairs\".");
        if (RespawnSeconds < 0)
            throw new InvalidOperationException("Zone respawn seconds cannot be negative.");
        if (!Refill.IsValid())
            throw new InvalidOperationException($"Zone refill needs a list form id in hex and up to {ZoneRefill.MostTries} tries, or no tries.");
        if (OwnLists.FirstOrDefault(own => !own.IsValid()) is { } badOwn)
            throw new InvalidOperationException($"Zone own list '{badOwn.Note}' needs an id from {ZoneOwnList.FirstId:X8} up and entries with a form id in hex, a level and a weight from 1 to {ZoneOwnListEntry.MostWeight}.");
        if (OwnLists.Select(own => own.FormId()).Distinct().Count() != OwnLists.Count)
            throw new InvalidOperationException("Zone own lists need different ids.");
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

        if (SafePlaces.FirstOrDefault(place => !place.IsValid()) is { } badPlace)
            throw new InvalidOperationException($"Zone safe place '{badPlace.Note}' needs a position of three numbers and a yaw.");

        if (FixedSafePlace.Length > 0 && SafePlaces.All(place => place.Note != FixedSafePlace))
            throw new InvalidOperationException($"Zone fixed safe place '{FixedSafePlace}' must be the note of one of zones.safePlaces.");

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
            if (!zone.HasValidColor())
                throw new InvalidOperationException($"Zone '{zone.Id}' has the colour '{zone.Color}', which must be #rrggbb or left out.");
            if (zone.Fauna is { } fauna && (zone.Spawns || !fauna.IsValid()))
                throw new InvalidOperationException($"Zone '{zone.Id}' has fauna, which needs \"spawns\": false, a list and source lists as form ids in hex and a share in (0, 1].");
            if (zone.List.Length > 0 && !(OwnLists.FirstOrDefault(own => own.FormId() == zone.ListForm()) is { } list && list.LowestLevel() <= LowestLevel(zone)))
                throw new InvalidOperationException($"Zone '{zone.Id}' names the list '{zone.List}', which must be one of zones.ownLists with an entry at or below the zone's lowest level.");
        }
    }

    private static int LowestLevel(ZoneDefinition zone) => zone.Mode switch
    {
        ZoneMode.Fixed or ZoneMode.Gradient or ZoneMode.ScalesAbove => zone.MinLevel,
        ZoneMode.PartyLowest => ZoneLevels.Minimum,
    };

    private static bool HasValidLevels(ZoneDefinition zone) => zone.Mode switch
    {
        ZoneMode.Fixed or ZoneMode.Gradient => zone.MinLevel >= ZoneLevels.Minimum && zone.MaxLevel >= zone.MinLevel && zone.MaxLevel <= ushort.MaxValue,
        ZoneMode.ScalesAbove => zone.MinLevel is >= ZoneLevels.Minimum and <= ushort.MaxValue,
        ZoneMode.PartyLowest => true,
    };
}
