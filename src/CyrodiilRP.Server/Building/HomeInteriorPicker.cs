using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// A plot's home is the shell of the house standing nearest its home door: placed by FarmHouse01, the home is a farmhouse
// inside; a plot whose houses have no shell gets the fallback one (BuildingSettings.ShellFallback). It follows the houses and
// doors placed, moved or taken away while the home holds its own pieces alone (its shell, door and marker) and nobody is
// inside: the old ones go, and the new shell's come on the next visit. A home chosen with Home in architect mode, or one
// built in, stays. Update thread only.
[Service]
internal sealed partial class HomeInteriorPicker(Plots plots, Homes homes, BuildingReferences references, Fire fire, ILogger logger)
{
    private const string PickJob = "building.home_pick";
    private const string MadeBy = "building:nearest-house";

    // The plots whose home is being written.
    private readonly HashSet<long> _picking = [];

    private void Start() => plots.PiecesChanged += OnPiecesChanged;

    private void Stop() => plots.PiecesChanged -= OnPiecesChanged;

    private void OnPiecesChanged(PiecesChange change)
    {
        var plot = change.Plot;
        if (plot.IsHome || _picking.Contains(plot.Id))
            return;

        var home = plots.FindHomeOf(plot.Id);
        var starts = home is null ? [] : plots.ListOn(home.Id);
        if (home is not null && (!ShellInteriors.IsShell(home.Interior) || !starts.All(HomeStartRefs.IsStart) || homes.IsOccupied(home.Id)))
            return;

        var onPlot = plots.ListOn(plot.Id);
        var door = onPlot.FirstOrDefault(piece => plots.Pieces.TryFind(piece.Piece, out var found) && found.HomeDoor);
        if (door is null)
            return;

        var buildings = onPlot
            .Select(piece => plots.Pieces.TryFind(piece.Piece, out var found) && HomeInteriorRules.BuildingOf(found, plots.Catalog) is { } name
                ? new HomeBuilding(name, piece.Position, piece.Rotation.Y)
                : null)
            .OfType<HomeBuilding>();
        var settings = plots.Settings;
        var shell = HomeInteriorRules.Nearest(door.Position, buildings, settings.HouseShells)
            ?? settings.HouseShells.FirstOrDefault(each => each.Buildings.Contains(settings.ShellFallback, StringComparer.OrdinalIgnoreCase));
        // The same shell is picked again only when its starts changed since (a shell gained a doorway)
        if (shell is null || homes.FindInterior(ShellInteriors.KeyOf(shell)) is not { } interior
            || (interior.Key == home?.Interior && starts.Count == interior.Starts.Count))
            return;

        _picking.Add(plot.Id);
        foreach (var start in starts.Where(start => start.RefId != 0))
            references.Delete(start.RefId);
        fire.Run(PickJob, async () =>
        {
            try
            {
                var area = interior.ListAreas()[0];
                if (home is not null && starts.Count > 0 && !await plots.RemoveObjectsAsync(home, starts))
                    return;

                var picked = home is null
                    ? await plots.AddHomeAsync(plot, interior.Key, area, interior.Arrival.Z, MadeBy)
                    : await plots.SetInteriorAsync(home, interior.Key, area, interior.Arrival.Z);
                if (picked is null)
                    return;

                homes.ForgetDimension(picked.Id);
                logger.LogInformation("[CyrodiilRP] Plot #{Plot}'s home is the shell of {Building}, the house nearest its door #{Door}.", plot.Id,
                    shell.Buildings[0], door.Id);
            }
            finally
            {
                _picking.Remove(plot.Id);
            }
        });
    }
}
