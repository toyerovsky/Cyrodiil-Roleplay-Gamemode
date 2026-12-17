using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Dungeons;

// One go at a dungeon in a copy of its own, from the first character in to the last one out. Its level and its count of
// characters only grow: who leaves the party or the dungeon makes it no easier for the rest. The copy is a dimension
// over the entrance, and each deeper level a party walks down to is a dimension of its own under the one above.
internal sealed class DungeonRun(DungeonRunKind kind, AreaId entrance, DimensionId root)
{
    private readonly HashSet<Guid> _members = [];
    private readonly HashSet<Guid> _inside = [];
    private readonly Dictionary<Guid, Awaited> _awaited = [];
    private readonly List<DungeonLevel> _levels = [new DungeonLevel(entrance, root)];

    public DungeonRunKind Kind { get; } = kind;

    public AreaId Entrance { get; } = entrance;

    public DimensionId Root { get; } = root;

    public FullAreaId EntranceArea => new(Root, Entrance);

    // Deepest first: the order the dimensions are deleted in.
    public IEnumerable<DimensionId> Dimensions => _levels.Select(level => level.Dimension).Reverse();

    public bool Covers(DimensionId dimension) => _levels.Any(level => level.Dimension == dimension);

    public DimensionId? DimensionOf(AreaId area) => _levels.FirstOrDefault(level => level.Area == area)?.Dimension;

    public void AddLevel(AreaId area, DimensionId dimension) => _levels.Add(new DungeonLevel(area, dimension));

    public int Level { get; private set; } = 1;

    public int Characters => _members.Count;

    // True once a character stood in the run's copy: before that its interior may not be loaded anywhere.
    public bool IsUnderWay { get; private set; }

    public bool IsAwaited(Guid character) => _awaited.ContainsKey(character);

    public IReadOnlyCollection<Guid> Inside => _inside;

    public bool IsOver => _inside.Count == 0 && _awaited.Count == 0;

    public bool Holds(Guid character) => _members.Contains(character);

    // Counts a character without walking them in: the party of the one who started the run.
    public void Count(Guid character, int? level)
    {
        _members.Add(character);
        Level = Math.Max(Level, level ?? 1);
    }

    // Seen at a level: one awaited into another level is still on the way there.
    public void Enter(Guid character, int? level, DimensionId at)
    {
        Count(character, level);
        _inside.Add(character);
        if (_awaited.TryGetValue(character, out var awaited) && (awaited.Into is null || awaited.Into == at))
            _awaited.Remove(character);
        IsUnderWay = true;
    }

    // Until a character on the way into a level has loaded there, the run waits for them as for one who dropped.
    public void Await(Guid character, long untilMs, DimensionId into) => _awaited[character] = new Awaited(untilMs, into);

    // mayReturn: the character dropped or died, so the run waits for them; walking out ends their part at once.
    public void Leave(Guid character, bool mayReturn, long nowMs, int graceSeconds)
    {
        if (_inside.Remove(character) && mayReturn && graceSeconds > 0)
            _awaited[character] = new Awaited(nowMs + graceSeconds * 1000L, null);
    }

    public List<Guid> Expire(long nowMs)
    {
        var late = _awaited.Where(wait => nowMs >= wait.Value.UntilMs).Select(wait => wait.Key).ToList();
        foreach (var character in late)
            _awaited.Remove(character);
        return late;
    }

    // Into: the level a character on the way is awaited at, null for one who dropped or died and may come back anywhere.
    private sealed record Awaited(long UntilMs, DimensionId? Into);
}
