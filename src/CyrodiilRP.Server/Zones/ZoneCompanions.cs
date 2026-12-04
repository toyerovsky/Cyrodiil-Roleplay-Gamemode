using System.Numerics;

namespace CyrodiilRP.Server.Zones;

// Who stands beside a creature a spawner rolled, and where (docs/features/zones.md, Companions).
internal static class ZoneCompanions
{
    public const float Distance = 250f;
    public const float Turn = 137f;

    // How many times a list is rolled to find a companion that differs: a kind that is one roll in nine is then
    // missed once in sixteen times.
    public const int Rolls = 24;

    private const uint Spread = 2654435761u;
    private const uint FullTurn = 360u;
    private const float RadiansPerDegree = MathF.PI / 180f;

    // The side differs from spawner to spawner and is the same for one spawner every time.
    public static Vector3 Beside(Vector3 position, uint spawnerRefId)
    {
        var angle = spawnerRefId * Spread % FullTurn * RadiansPerDegree;
        return position + new Vector3(MathF.Cos(angle) * Distance, MathF.Sin(angle) * Distance, 0f);
    }

    public static float Facing(float rotation) => (rotation + Turn) % FullTurn;

    public static ZoneCompanionKind KindFor(uint creature, bool rolledZoneList, ZoneCompanionSettings settings, IReadOnlyDictionary<uint, ZonePerson> people) =>
        settings.LeavesAlone(creature) ? ZoneCompanionKind.Nobody
        : people.ContainsKey(creature) ? ZoneCompanionKind.OtherPerson
        : rolledZoneList && !settings.KeepsToItsKind(creature) ? ZoneCompanionKind.OtherCreature
        : ZoneCompanionKind.SameForm;

    // The first of the rolled that is a person of another race or sex, or else the first other person (a list of one
    // race and sex has no other look), or 0.
    public static uint OtherPerson(uint person, IEnumerable<uint> rolled, IReadOnlyDictionary<uint, ZonePerson> people)
    {
        var looks = people[person];
        var other = 0u;
        foreach (var form in rolled)
        {
            if (form == person || !people.TryGetValue(form, out var found))
                continue;
            if (!found.LooksLike(looks))
                return form;
            if (other == 0)
                other = form;
        }
        return other;
    }

    // The first of the rolled that is another creature, no person and no animal that keeps to its kind, or 0.
    public static uint OtherCreature(uint creature, IEnumerable<uint> rolled, ZoneCompanionSettings settings, IReadOnlyDictionary<uint, ZonePerson> people) =>
        rolled.FirstOrDefault(form => form != creature && !people.ContainsKey(form) && !settings.KeepsToItsKind(form));

    // The level the SDK rolls a creature's leveled items at: the creature's own, never above the level it spawned at.
    public static int InventoryLevel(int ownLevel, bool followsPlayer, int lowest, int highest, int spawnLevel)
    {
        if (!followsPlayer)
            return Math.Min(spawnLevel, ownLevel);
        var level = spawnLevel + ownLevel;
        level = lowest != 0 && level < lowest ? lowest : highest != 0 && level > highest ? highest : Math.Max(level, ZoneLevels.Minimum);
        return Math.Min(spawnLevel, level);
    }
}
