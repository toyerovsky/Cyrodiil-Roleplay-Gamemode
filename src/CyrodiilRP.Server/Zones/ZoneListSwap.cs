namespace CyrodiilRP.Server.Zones;

// A weak leveled list a zone's spawners roll from a stronger one instead, from a zone level on. "share" of the
// spawners swap, picked by their reference, so part of a mixed list keeps its game.
internal sealed class ZoneListSwap
{
    public string Note { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public int MinLevel { get; set; } = ZoneLevels.Minimum;
    public double Share { get; set; } = 1;

    public uint FromForm() => ZoneMap.TryParseFormId(From, out var form) ? form : 0;

    public uint ToForm() => ZoneMap.TryParseFormId(To, out var form) ? form : 0;

    public bool IsValid() => FromForm() != 0 && ToForm() != 0 && MinLevel >= ZoneLevels.Minimum
        && double.IsFinite(Share) && Share is > 0 and <= 1;
}
