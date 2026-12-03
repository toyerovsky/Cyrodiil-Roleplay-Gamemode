using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Dungeons;

// One go at a dungeon, from the first character in to the last one out. Its level and its count of characters only
// grow: who leaves the party or the dungeon makes it no easier for the rest.
internal sealed class DungeonRun(AreaId area)
{
    private readonly HashSet<Guid> _members = [];
    private readonly HashSet<Guid> _inside = [];
    private readonly Dictionary<Guid, long> _awaited = [];

    public AreaId Area { get; } = area;

    public int Level { get; private set; } = 1;

    public int Characters => _members.Count;

    // True once the dungeon was set to fill anew for this run.
    public bool IsReset { get; set; }

    public IReadOnlyCollection<Guid> Inside => _inside;

    public bool IsOver => _inside.Count == 0 && _awaited.Count == 0;

    public bool Holds(Guid character) => _members.Contains(character);

    // Counts a character without walking them in: the party of the one who started the run.
    public void Count(Guid character, int? level)
    {
        _members.Add(character);
        Level = Math.Max(Level, level ?? 1);
    }

    public void Enter(Guid character, int? level)
    {
        Count(character, level);
        _inside.Add(character);
        _awaited.Remove(character);
    }

    // mayReturn: the character dropped or died, so the run waits for them; walking out ends their part at once.
    public void Leave(Guid character, bool mayReturn, long nowMs, int graceSeconds)
    {
        if (_inside.Remove(character) && mayReturn && graceSeconds > 0)
            _awaited[character] = nowMs + graceSeconds * 1000L;
    }

    public List<Guid> Expire(long nowMs)
    {
        var late = _awaited.Where(wait => nowMs >= wait.Value).Select(wait => wait.Key).ToList();
        foreach (var character in late)
            _awaited.Remove(character);
        return late;
    }
}
