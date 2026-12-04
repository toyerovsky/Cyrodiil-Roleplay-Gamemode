namespace CyrodiilRP.Server.Zones;

internal static class ZoneLevels
{
    public const int Minimum = 1;
    private const uint HorizontalMix = 73856093;
    private const uint VerticalMix = 19349663;

    public static int ForCell(ZoneDefinition zone, ZoneCell cell, int partyLowest) => zone.Mode switch
    {
        ZoneMode.Fixed => zone.MinLevel + (int)(unchecked((uint)cell.LevelKey.X * HorizontalMix ^ (uint)cell.LevelKey.Y * VerticalMix)
            % (uint)(zone.MaxLevel - zone.MinLevel + 1)),
        ZoneMode.Gradient => zone.MinLevel + (int)Math.Round((zone.MaxLevel - zone.MinLevel)
            * Math.Clamp(Math.Sqrt(Math.Pow((double)cell.X - zone.Origin[0], 2) + Math.Pow((double)cell.Y - zone.Origin[1], 2)) / zone.Radius, 0, 1),
            MidpointRounding.AwayFromZero),
        ZoneMode.ScalesAbove => Math.Max(zone.MinLevel, Math.Max(Minimum, partyLowest)),
        ZoneMode.PartyLowest => Math.Max(Minimum, partyLowest),
    };

    public static int Lowest<T>(IEnumerable<T> occupants, Func<T, IEnumerable<T>> partyMembers, Func<T, int?> onlineLevel) where T : notnull =>
        occupants.SelectMany(player => partyMembers(player).Prepend(player)).Distinct()
            .Select(onlineLevel).OfType<int>().Select(level => Math.Max(Minimum, level)).DefaultIfEmpty(Minimum).Min();

    public static int Offset(int cellLevel, int sessionLevel) => Math.Clamp(cellLevel, Minimum, ushort.MaxValue) - sessionLevel;

    // A zone that keeps the game's creatures (the sewers) keeps the game's lists too, and so does a kept list anywhere.
    public static bool KeepsGame(ZoneDefinition zone, uint original, ZoneSettings settings) => !zone.RemoveWeak || settings.Keeps(original);

    public static uint ListIn(ZoneDefinition zone, uint original, uint spawnerRefId, int zoneLevel, ZoneSettings settings) =>
        KeepsGame(zone, original, settings) ? original : OwnOr(zone, original, ListFor(original, spawnerRefId, zoneLevel, settings.Lists), settings);

    // The zone's own list, for a spawner of a list the swaps name (at any zone level) and for one the save handed
    // over already swapped.
    private static uint OwnOr(ZoneDefinition zone, uint original, uint swapped, ZoneSettings settings) =>
        zone.ListForm() != 0 && (settings.Swaps(original) || settings.PutsOn(original)) ? zone.ListForm() : swapped;

    // The list a safe zone's spawner still rolls, or 0 where it rolls nothing.
    public static uint FaunaIn(ZoneDefinition zone, uint original, uint spawnerRefId) =>
        !zone.Spawns && zone.Fauna is { } fauna && fauna.Rolls(original, spawnerRefId) ? fauna.ListForm() : 0;

    // The list an empty spawner rolls again: the zone's own or else the refill list, or its own where the game's
    // creatures are kept.
    public static uint RefillIn(ZoneDefinition zone, uint original, ZoneSettings settings) =>
        KeepsGame(zone, original, settings) ? original : zone.ListForm() != 0 ? zone.ListForm() : settings.Refill.ListForm();

    // The list a spawner rolls: of the swaps of its own list that the zone's level reaches, the one with the highest
    // level, if the spawner is in its share.
    public static uint ListFor(uint original, uint spawnerRefId, int zoneLevel, IReadOnlyList<ZoneListSwap> swaps)
    {
        ZoneListSwap? reached = null;
        foreach (var swap in swaps)
        {
            if (swap.FromForm() == original && zoneLevel >= swap.MinLevel && (reached is null || swap.MinLevel > reached.MinLevel))
                reached = swap;
        }
        return reached is not null && Picks(spawnerRefId, reached.Share) ? reached.ToForm() : original;
    }

    // A fixed share of spawners by reference, the same every pass and every restart.
    public static bool Picks(uint spawnerRefId, double share) => share >= 1 || unchecked(spawnerRefId * 2654435761u) % 1000 < share * 1000;

    public static bool Removes(ZoneDefinition zone, uint creature, uint original, int zoneLevel, ZoneSettings settings) =>
        !zone.Spawns || (!KeepsGame(zone, original, settings)
            && settings.Remove.Any(removal => removal.CreatureForm() == creature && zoneLevel >= removal.FromLevel));

    public static float Strength(float amount, bool npcAttacks, double health, double damage, int players, ZoneSettings settings) =>
        amount >= 0 ? amount : npcAttacks ? (float)(amount * damage)
            : (float)(amount / (health * (1 + settings.GroupHealthPerPlayer * Math.Max(0, players - 1))));
}
