using CyrodiilRP.Server.Zones;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;

namespace CyrodiilRP.Server.Dungeons;

internal static class DungeonRules
{
    // What the zones read for a dungeon with a run: the game's own lists and creatures, at the run's level.
    public static readonly ZoneDefinition Zone = new()
    {
        Id = "dungeon", Name = new() { ["en"] = "Dungeon", ["pl"] = "Loch" }, RemoveWeak = false,
    };

    public static bool IsInterior(AreaId area) => area.ToManaged().StartsWith(OblivionAreaIds.InteriorAreaMapName, StringComparison.Ordinal);

    public static double Health(int characters, DungeonSettings settings) => settings.HealthPerPlayer * Math.Max(1, characters);

    public static double Damage(int characters, DungeonSettings settings) =>
        Math.Min(settings.DamagePerPlayer * Math.Max(1, characters), settings.MostDamage);

    // A loss of health between a player and a creature: the creature's hit grows, the player's hit shrinks (which is
    // the creature's health grown).
    public static float Strength(float amount, bool npcAttacks, int characters, DungeonSettings settings) =>
        amount >= 0 ? amount : npcAttacks ? (float)(amount * Damage(characters, settings)) : (float)(amount / Health(characters, settings));
}
