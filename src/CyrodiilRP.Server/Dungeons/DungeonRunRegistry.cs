using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Dungeons;

// The runs going on, by the dungeon's area. Kept apart from Dungeons so the zones and the parties can read them.
[Service]
internal sealed partial class DungeonRunRegistry
{
    private readonly Dictionary<AreaId, DungeonRun> _runs = [];

    public IReadOnlyCollection<DungeonRun> All => _runs.Values;

    public DungeonRun? Find(AreaId area) => _runs.GetValueOrDefault(area);

    public bool Holds(Guid character) => _runs.Values.Any(run => run.Holds(character));

    public DungeonRun Begin(AreaId area)
    {
        var run = new DungeonRun(area);
        _runs.Add(area, run);
        return run;
    }

    public void End(AreaId area) => _runs.Remove(area);
}
