using System.Diagnostics.CodeAnalysis;
using CyrodiilRP.Common.Building;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Building;

// The plots, by id, homes with them. A home is in no area's list of plots: it is found by its plot outside. Nothing here
// waits for the database: Plots writes first and tells this after. Update thread only.
internal sealed class PlotRegistry
{
    private readonly Dictionary<long, PlotRecord> _plots = [];

    // The plots outside, homes not among them.
    public IReadOnlyCollection<PlotRecord> All => _plots.Values.Where(p => !p.IsHome).ToList();

    public PlotRecord? FindHomeOf(long plotId) => _plots.Values.FirstOrDefault(p => p.HomeOf == plotId);

    public bool TryFind(long id, [NotNullWhen(true)] out PlotRecord? plot) => _plots.TryGetValue(id, out plot);

    public IReadOnlyList<PlotRecord> ListIn(AreaId area) => _plots.Values.Where(p => !p.IsHome && p.AreaId == area).OrderBy(p => p.Id).ToList();

    // The plot whose tiles hold the point, of those in the area.
    public PlotRecord? FindAt(AreaId area, float x, float y) =>
        _plots.Values.Where(p => !p.IsHome && p.AreaId == area && p.Box.Contains(x, y)).OrderBy(p => p.Id).FirstOrDefault();

    public int CountOwnedBy(long characterId) => _plots.Values.Count(p => !p.IsHome && p.OwnerCharacterId == characterId);

    public bool Overlaps(AreaId area, PlotBox box) => _plots.Values.Any(p => !p.IsHome && p.AreaId == area && p.Box.Overlaps(box));

    // What was read at start. A plot made while the read was on its way is here already.
    public void Load(IEnumerable<PlotRecord> plots)
    {
        foreach (var plot in plots)
            _plots.TryAdd(plot.Id, plot);
    }

    public void Add(PlotRecord plot) => _plots.Add(plot.Id, plot);

    // A plot changed in place. False when it is gone.
    public bool Replace(PlotRecord plot)
    {
        if (!_plots.ContainsKey(plot.Id))
            return false;

        _plots[plot.Id] = plot;
        return true;
    }

    public bool Remove(long id) => _plots.Remove(id);
}
