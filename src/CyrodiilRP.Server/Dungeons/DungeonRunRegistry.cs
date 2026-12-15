using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Dungeons;

// The runs going on, by the dimension of their entrance. Kept apart from Dungeons so the zones and the parties can read
// them.
[Service]
internal sealed partial class DungeonRunRegistry
{
    private readonly Dictionary<DimensionId, DungeonRun> _runs = [];

    public IReadOnlyCollection<DungeonRun> All => _runs.Values;

    // The run any of whose levels is in the dimension.
    public DungeonRun? Find(DimensionId dimension) => _runs.Values.FirstOrDefault(run => run.Covers(dimension));

    public bool Holds(Guid character) => _runs.Values.Any(run => run.Holds(character));

    // Where a character coming in from outside goes: the run with that level that already counts one of their party,
    // else, for one without a party, the run everyone without a party shares there.
    public DungeonRun? FindEntry(AreaId area, IReadOnlyCollection<Guid> party, bool alone) =>
        _runs.Values.FirstOrDefault(run => run.DimensionOf(area) is not null && party.Any(run.Holds))
        ?? (alone ? _runs.Values.FirstOrDefault(run => run.Kind == DungeonRunKind.Shared && run.Entrance == area) : null);

    public DungeonRun Begin(DungeonRunKind kind, AreaId entrance, DimensionId root)
    {
        var run = new DungeonRun(kind, entrance, root);
        _runs.Add(root, run);
        return run;
    }

    public void End(DungeonRun run) => _runs.Remove(run.Root);
}
