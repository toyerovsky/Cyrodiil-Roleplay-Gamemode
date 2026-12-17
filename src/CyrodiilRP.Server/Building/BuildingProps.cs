using System.Numerics;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// Each player's game stands the signs and pieces of the plots near its character, and only those: a prop placed for
// everyone (IProps) names no area, and two areas reuse the same coordinates. A player is told the plots near them as they
// come into an area or walk near one, each plot's pieces once, then only the pieces a change placed, moved or took away,
// so a change costs the players near that plot alone, by its size.
[Service]
internal sealed partial class BuildingProps(RpcHandlers rpc, OnlinePlayers online, Proximity proximity, Plots plots, Homes homes, Timers timers,
    ILogger logger)
{
    // A piece's last number in PiecesStood: whether it blocks whoever walks into it.
    private const float Collides = 1f;
    private const float WalksThrough = 0f;

    // A piece's light's reach in PiecesStood when it brings none.
    private const float NoLight = 0f;

    // A plot's last number in PlotsHere, and a piece's in PiecesStood.
    private const float PlotOutside = 1f;
    private const float Home = 0f;
    private const float PlotOutsideNoSign = 2f;
    private const float Plain = 0f;
    private const float Marker = 1f;
    private const float Shell = 2f;

    private const float CentimetresPerMetre = 100f;

    // The most pieces a message carries: a plot of more goes in several, none near the limit of a message.
    private const int MostPiecesAMessage = 250;

    private const string LookJob = "building.areas";

    // The area each player's game was last told, and which plots of it.
    private readonly Dictionary<OnlinePlayer, ToldPlots> _told = [];

    private void Start()
    {
        rpc.BuildingAsked += OnAsked;
        online.Left += player => _told.Remove(player);
        plots.PlotsChanged += OnPlotsChanged;
        plots.PiecesChanged += OnPiecesChanged;
        timers.RunEvery(LookJob, BuildingRules.LookEvery, Look);
    }

    // An area changes with a load, which the server sees as it happens and the game only once it is over, and a player
    // walks near a plot or away from one.
    private void Look()
    {
        foreach (var player in online.All)
            Tell(player, ToldAgain.OnlyWhatChanged);
    }

    // The game dropped what it showed: every plot near and its pieces again.
    private void OnAsked(PlayerId id)
    {
        if (online.TryGet(id, out var player))
            Tell(player, ToldAgain.Everything);
    }

    private void OnPlotsChanged(AreaId changed)
    {
        foreach (var (player, told) in _told.ToList())
        {
            if (told.Area == changed)
                Tell(player, ToldAgain.ThePlots);
        }
    }

    // In a home, the home alone, whatever plots its interior's area has elsewhere.
    private List<PlotRecord> ListNear(OnlinePlayer player, AreaId area, Vector3 position, ToldPlots? told)
    {
        if (homes.TryFindHomeHere(player, out var home))
            return [home];

        var reach = plots.Settings.ShowPiecesWithinMetres * CentimetresPerMetre;
        return plots.ListIn(area)
            .Where(plot => PlotReach.IsNear(plot.Box, position, reach, told is not null && told.Plots.Contains(plot.Id)))
            .ToList();
    }

    private void OnPiecesChanged(PiecesChange change)
    {
        foreach (var (player, told) in _told)
        {
            if (!told.Plots.Contains(change.Plot.Id))
                continue;

            SendPieces(player, change.Plot.Id, change.Stood);
            if (change.Gone.Count > 0)
                rpc.SendPiecesGone(player.Id, change.Gone.ToArray());
        }
    }

    private void Tell(OnlinePlayer player, ToldAgain again)
    {
        if (!proximity.TryLocate(player.Id, out var area, out var position))
            return;

        var told = again != ToldAgain.Everything && _told.TryGetValue(player, out var was) && was.Area == area ? was : null;
        var near = ListNear(player, area, position, told);
        var ids = near.Select(plot => plot.Id).ToHashSet();
        if (told is not null && again == ToldAgain.OnlyWhatChanged && ids.SetEquals(told.Plots))
            return;

        var plotNumbers = near.SelectMany(p => new[]
        {
            p.Box.FirstTileX, p.Box.FirstTileY, p.Box.Width, p.Box.Depth, p.Box.GroundZ, p.Box.Height,
            p.SignPosition.X, p.SignPosition.Y, p.SignPosition.Z, p.SignYaw, RoleOf(p),
        }).ToArray();
        rpc.SendPlotsHere(player.Id, plots.Settings.SignAsset, ids.ToArray(), plotNumbers);
        foreach (var plot in near.Where(plot => told is null || !told.Plots.Contains(plot.Id)))
            SendPieces(player, plot.Id, plots.ListOn(plot.Id));

        _told[player] = new ToldPlots(area, ids);
    }

    private static float RoleOf(PlotRecord plot) => plot.IsHome ? Home : PlotSaleRules.ShowsSign(plot) ? PlotOutside : PlotOutsideNoSign;

    private void SendPieces(OnlinePlayer player, long plotId, IReadOnlyList<PlotObjectRecord> pieces)
    {
        foreach (var chunk in pieces.Chunk(MostPiecesAMessage))
        {
            var ids = new List<long>(chunk.Length);
            var assets = new List<string>(chunk.Length);
            var numbers = new List<float>(chunk.Length * BuildingRules.NumbersPerPiece);
            var references = new List<long>(chunk.Length);
            foreach (var piece in chunk)
            {
                if (!plots.Pieces.TryFind(piece.Piece, out var found))
                {
                    // A key the catalogue lost stays in the database, unseen, until the staff put it back or remove the plot.
                    logger.LogError("[CyrodiilRP] Piece #{Piece} on plot #{Plot} is '{Key}', which the building catalogue does not list.",
                        piece.Id, piece.PlotId, piece.Piece);
                    continue;
                }

                ids.Add(piece.Id);
                assets.Add(found.Asset);
                var light = found.Light;
                numbers.AddRange([piece.Position.X, piece.Position.Y, piece.Position.Z, piece.Rotation.X, piece.Rotation.Y, piece.Rotation.Z,
                    found.Scale, piece.Collides ? Collides : WalksThrough, light?.Red ?? 0, light?.Green ?? 0, light?.Blue ?? 0, light?.Reach ?? NoLight,
                    found.HomeMarker ? Marker : piece.PlacedByRef == HomeStartRefs.Shell ? Shell : Plain]);
                references.Add(piece.RefId);
            }

            if (ids.Count > 0)
                rpc.SendPiecesStood(player.Id, plotId, ids.ToArray(), assets.ToArray(), numbers.ToArray(), references.ToArray());
        }
    }

    private sealed record ToldPlots(AreaId Area, IReadOnlySet<long> Plots);

    // What a player is told when the server looks again.
    private enum ToldAgain
    {
        // Only when they came near another plot, walked away from one or into another area.
        OnlyWhatChanged,

        // The plots near, a plot of the area having changed, and the pieces of a plot near them for the first time.
        ThePlots,

        // Every plot near and all its pieces, as for a game that dropped what it showed.
        Everything,
    }
}
