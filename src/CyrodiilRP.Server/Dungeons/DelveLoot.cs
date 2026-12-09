using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Server.Dungeons;

// The mode's own delve loot (delve-loot.json): a Standard, an Epic and a Legendary table per band of zone levels, and
// each zone's odds of them. delve.tables and delve.zones in server/config.json take its place when written.
internal sealed record DelveLoot
{
    public Dictionary<string, List<GoodieLoot>> Tables { get; init; } = [];

    public Dictionary<string, DelveZoneTiers> Zones { get; init; } = [];
}
