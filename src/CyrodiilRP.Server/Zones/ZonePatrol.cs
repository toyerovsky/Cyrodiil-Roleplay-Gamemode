namespace CyrodiilRP.Server.Zones;

// A guard the server stands in a Tamriel cell, wandering around its spot.
internal sealed class ZonePatrol
{
    public string Note { get; set; } = string.Empty;
    public string Npc { get; set; } = string.Empty;
    public int[] Cell { get; set; } = [];
    public float[] Position { get; set; } = [];
    public float Radius { get; set; } = 1000;
    public List<string> Outfit { get; set; } = [];

    public uint NpcForm() => ZoneMap.TryParseFormId(Npc, out var form) ? form : 0;

    public bool IsValid() => NpcForm() != 0 && Cell.Length == ZoneMap.Coordinates && Position.Length == 3
        && Position.All(float.IsFinite) && float.IsFinite(Radius) && Radius > 0
        && Outfit.All(piece => ZoneMap.TryParseFormId(piece, out _));
}
