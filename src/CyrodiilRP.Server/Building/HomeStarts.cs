using System.Numerics;
using CyrodiilRP.Data;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// A home whose interior has pieces to start with (a house's shell, its door out and a light) gets them the first time
// someone comes in while nothing stands there, once the interior's cell is loaded: the door, the game's own object, is made
// in it, and just after a load the server does not know the cell yet. Update thread only.
[Service]
internal sealed partial class HomeStarts(Homes homes, Plots plots, BuildingReferences references, Fire fire, Timers timers, SystemClock clock,
    ILogger logger)
{
    private const string StartJob = "building.home_start";
    private const string RetryJob = "building.home_start_retry";
    private static readonly TimeSpan RetryEvery = TimeSpan.FromMilliseconds(500);

    // How long a home waits for its cell before its pieces are given up on, in milliseconds.
    private const long WaitsMs = 30_000;

    // The homes waiting for their cell, with who came in and since when; and those whose pieces are being written.
    private readonly Dictionary<long, Waiting> _waiting = [];
    private readonly HashSet<long> _starting = [];

    private void Start()
    {
        homes.Arrived += OnArrived;
        timers.RunEvery(RetryJob, RetryEvery, Retry);
    }

    private void Stop() => homes.Arrived -= OnArrived;

    private void OnArrived(OnlinePlayer player, PlotRecord home)
    {
        if (homes.FindInterior(home.Interior) is { Starts.Count: > 0 } && plots.CountOn(home.Id) == 0 && !_starting.Contains(home.Id))
            _waiting.TryAdd(home.Id, new Waiting(player, clock.MonotonicMs));
    }

    private void Retry()
    {
        foreach (var (homeId, waiting) in _waiting.ToList())
        {
            if (!plots.TryFindPlot(homeId, out var home) || plots.CountOn(homeId) > 0 || !waiting.Player.IsLive)
            {
                _waiting.Remove(homeId);
                continue;
            }

            if (TryPlace(waiting.Player, home))
            {
                _waiting.Remove(homeId);
                continue;
            }

            if (clock.MonotonicMs - waiting.SinceMs <= WaitsMs)
                continue;

            _waiting.Remove(homeId);
            logger.LogError("[CyrodiilRP] Home #{Home}: its cell never loaded around {Player}, so it starts with nothing.", homeId, waiting.Player.Ref);
        }
    }

    // False while the cell the door is made in is not loaded yet.
    private bool TryPlace(OnlinePlayer player, PlotRecord home)
    {
        if (homes.FindInterior(home.Interior) is not { } interior)
            return true;

        // The door out is the door it was entered by
        var outsideDoor = plots.FindOutside(home) is { } outside
            ? plots.ListOn(outside.Id).Select(piece => plots.Pieces.TryFind(piece.Piece, out var found) ? found : null).FirstOrDefault(found => found?.HomeDoor == true)
            : null;
        var placing = new List<StartPiece>();
        foreach (var start in interior.Starts)
        {
            if (!plots.Pieces.TryFind(start.Piece, out var piece))
            {
                logger.LogError("[CyrodiilRP] Interior '{Interior}' starts with '{Piece}', which the building catalogue does not list.", interior.Key, start.Piece);
                continue;
            }

            if (piece.HomeDoor && outsideDoor is not null)
                piece = outsideDoor;

            placing.Add(new StartPiece(piece, interior.Arrival + new Vector3(start.X, start.Y, start.Z), new Vector3(0f, start.Yaw, 0f), 0));
        }

        for (var index = 0; index < placing.Count; index++)
        {
            var start = placing[index];
            if (start.Piece.Object == PieceObject.Mesh)
                continue;

            var refId = references.Create(start.Piece, player, start.Position, start.Rotation.Y);
            if (refId == 0)
            {
                // The cell is not there yet: what was made goes, and all of it is made again on the next try
                foreach (var made in placing.Take(index).Where(made => made.RefId != 0))
                    references.Delete(made.RefId);
                return false;
            }

            placing[index] = start with { RefId = refId };
        }

        _starting.Add(home.Id);
        fire.Run(StartJob, async () =>
        {
            try
            {
                foreach (var start in placing)
                    await plots.AddObjectAsync(home, start.Piece, start.Position, start.Rotation, PlotObjectState.Built, start.RefId,
                        start.Piece.Object == PieceObject.Mesh && !start.Piece.HomeMarker ? HomeStartRefs.Shell : HomeStartRefs.Start);
                logger.LogInformation("[CyrodiilRP] Home #{Home} ({Interior}) starts with {Count} piece(s).", home.Id, interior.Key, placing.Count);
            }
            finally
            {
                _starting.Remove(home.Id);
            }
        });
        return true;
    }

    private sealed record Waiting(OnlinePlayer Player, long SinceMs);

    private sealed record StartPiece(Piece Piece, Vector3 Position, Vector3 Rotation, uint RefId);
}
