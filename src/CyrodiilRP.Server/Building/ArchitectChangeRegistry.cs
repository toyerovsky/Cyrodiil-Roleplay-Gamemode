namespace CyrodiilRP.Server.Building;

// The last changes of each architect, by their account, the newest last, for Ctrl+Z: each a step of one or more changes
// made at once (pieces moved or removed together), which Ctrl+Z takes back together. Kept through a relog, not a restart.
// Update thread only.
internal sealed class ArchitectChangeRegistry
{
    public const int MostSteps = 20;

    private readonly Dictionary<string, List<IReadOnlyList<ArchitectChange>>> _steps = new(StringComparer.Ordinal);

    public void Record(string architect, ArchitectChange change) => Record(architect, [change]);

    // A move of the pieces the newest step moved already adds nothing: undone, they go back to where they first stood.
    public void Record(string architect, IReadOnlyList<ArchitectChange> step)
    {
        if (step.Count == 0)
            throw new ArgumentException("A step changes at least one piece.", nameof(step));

        if (!_steps.TryGetValue(architect, out var list))
            _steps[architect] = list = [];

        if (list.Count > 0 && IsSameMove(list[^1], step))
            return;

        list.Add(step);
        if (list.Count > MostSteps)
            list.RemoveAt(0);
    }

    // The newest step on the plot, taken off the list.
    public bool TryTake(string architect, long plotId, out IReadOnlyList<ArchitectChange> step)
    {
        step = [];
        if (!_steps.TryGetValue(architect, out var list))
            return false;

        var at = list.FindLastIndex(each => each[0].PlotId == plotId);
        if (at < 0)
            return false;

        step = list[at];
        list.RemoveAt(at);
        return true;
    }

    // A piece placed again has a new id, which the older changes to it now name.
    public void Renumber(string architect, long oldId, long newId)
    {
        if (!_steps.TryGetValue(architect, out var list))
            return;

        for (var index = 0; index < list.Count; index++)
        {
            if (list[index].Any(change => change.PieceId == oldId))
                list[index] = list[index].Select(change => change.PieceId == oldId ? change with { PieceId = newId } : change).ToList();
        }
    }

    public void ForgetPlot(long plotId)
    {
        foreach (var list in _steps.Values)
            list.RemoveAll(each => each[0].PlotId == plotId);
    }

    private static bool IsSameMove(IReadOnlyList<ArchitectChange> last, IReadOnlyList<ArchitectChange> step) =>
        last.Count == step.Count && last.All(change => change.Kind == ArchitectChangeKind.Moved) && step.All(change => change.Kind == ArchitectChangeKind.Moved)
        && last.Select(change => change.PieceId).Order().SequenceEqual(step.Select(change => change.PieceId).Order());
}
