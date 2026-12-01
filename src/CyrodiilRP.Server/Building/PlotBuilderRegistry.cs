namespace CyrodiilRP.Server.Building;

// The builders the owners let build on their plots, by plot. Update thread only.
internal sealed class PlotBuilderRegistry
{
    private readonly Dictionary<long, List<PlotBuilderRecord>> _byPlot = [];

    public void Load(IEnumerable<PlotBuilderRecord> builders)
    {
        _byPlot.Clear();
        foreach (var builder in builders)
            Put(builder);
    }

    public void Put(PlotBuilderRecord builder)
    {
        var builders = _byPlot.TryGetValue(builder.PlotId, out var known) ? known : _byPlot[builder.PlotId] = [];
        builders.RemoveAll(each => each.CharacterId == builder.CharacterId);
        builders.Add(builder);
        builders.Sort((one, other) => string.Compare(one.Name, other.Name, StringComparison.Ordinal));
    }

    public void Remove(long plotId, long characterId)
    {
        if (_byPlot.TryGetValue(plotId, out var builders))
            builders.RemoveAll(each => each.CharacterId == characterId);
    }

    public void RemovePlot(long plotId) => _byPlot.Remove(plotId);

    public bool IsBuilder(long plotId, long characterId) =>
        _byPlot.TryGetValue(plotId, out var builders) && builders.Exists(each => each.CharacterId == characterId);

    public IReadOnlyList<PlotBuilderRecord> ListOn(long plotId) => _byPlot.TryGetValue(plotId, out var builders) ? builders.ToList() : [];
}
