namespace CyrodiilRP.Data;

// An interior the server has seen to be a dungeon (spawners in it, no level zone over it), so a later entry goes into
// an instance of it straight away.
public sealed class KnownDungeon
{
    public string AreaId { get; set; } = string.Empty;

    public DateTimeOffset LearnedAt { get; set; }
}
