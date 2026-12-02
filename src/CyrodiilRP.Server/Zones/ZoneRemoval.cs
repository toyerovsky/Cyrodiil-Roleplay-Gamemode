namespace CyrodiilRP.Server.Zones;

// A creature a spawner rolled that the server deletes at once in a zone from this level on.
internal sealed class ZoneRemoval
{
    public string Note { get; set; } = string.Empty;
    public string Creature { get; set; } = string.Empty;
    public int FromLevel { get; set; } = ZoneLevels.Minimum;

    public uint CreatureForm() => ZoneMap.TryParseFormId(Creature, out var form) ? form : 0;

    public bool IsValid() => CreatureForm() != 0 && FromLevel >= ZoneLevels.Minimum;
}
