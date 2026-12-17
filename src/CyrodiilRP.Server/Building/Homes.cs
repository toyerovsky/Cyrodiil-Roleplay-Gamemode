using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Movement;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using CyrodiilRP.Server.Sanctions;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Serverside.World;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Dimensions;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Building;

// A plot's home: the interior its owner chose, in a dimension of its own, so every home of the same interior is a world of
// its own. A home door on the plot takes a character in, onto its walk-in spot or, as a load door, through it: its game
// object is linked to the interior's own door (DoorwaySeedOrigin.LinkedRefId), which makes every game take it as the town's
// door into that interior. A home door inside, or the interior's own front door, takes them back out to the door they came
// in by. A character who left the game inside wakes up outside. Update thread only.
[Service]
internal sealed partial class Homes(
    Plots plots,
    PlotLockRegistry locks,
    ILockPasses lockPasses,
    OnlinePlayers online,
    Proximity proximity,
    PlayerMoves moves,
    IDimensions dimensions,
    WorldRefs refs,
    Persistence persistence,
    RpChat chat,
    GameThread gameThread,
    IEntities entities,
    Freezes freezes,
    Callbacks callbacks,
    RpcHandlers rpc,
    Fire fire,
    Timers timers,
    SystemClock clock,
    ILogger logger)
{
    private const string WatchJob = "building.homes";
    private const string LoadVisitsJob = "building.home_visits";
    private const string PutVisitJob = "building.home_visit_put";
    private const string RemoveVisitJob = "building.home_visit_remove";
    private const string LeaveJob = "building.home_leave";
    private const string DimensionPrefix = "cyrodiilrp-home-";
    private static readonly TimeSpan WatchEvery = TimeSpan.FromMilliseconds(250);

    private readonly HomeDimensionRegistry _dimensions = new();
    private readonly HomeTripRegistry _trips = new();

    // The home each character was inside when the server last heard, by character id: read at start.
    private readonly Dictionary<long, long> _visits = [];

    // The characters held still where they arrived, by character id, until when on the monotonic clock.
    private readonly Dictionary<long, long> _held = [];

    private const string ArrivedEvent = "building.home_arrived";
    private const long MillisecondsPerSecond = 1000;

    // A character came into a home: whoever came, and the home.
    public event Action<OnlinePlayer, PlotRecord>? Arrived;

    // The doors of the homes' interiors found locked and opened, each said once.
    private readonly HashSet<uint> _unlocked = [];



    // The home doors placed, read again after a change of pieces.
    private IReadOnlyList<PlotObjectRecord>? _doors;

    private BuildingSettings Settings => plots.Settings;

    // The live dimensions of the homes, where the building's game objects inside them are.
    public IReadOnlyList<DimensionId> LiveDimensions => _dimensions.Live;

    private void Start()
    {
        plots.PiecesChanged += _ => _doors = null;
        plots.PlotsChanged += _ => _doors = null;
        plots.PlotRemoved += OnPlotRemoved;
        rpc.HomeLetGoAsked += OnLetGoAsked;
        fire.Run(LoadVisitsJob, LoadVisitsAsync);
        timers.RunEvery(WatchJob, WatchEvery, Watch);
    }

    private async Task LoadVisitsAsync()
    {
        List<HomeVisit> visits;
        try
        {
            visits = await persistence.Reader.RunAsync(PlotBook.LoadVisitsAsync);
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The home visits could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, BuildingRules.LoadRetry.TotalSeconds);
            timers.RunAfter(LoadVisitsJob, BuildingRules.LoadRetry, () => fire.Run(LoadVisitsJob, LoadVisitsAsync));
            return;
        }

        foreach (var visit in visits)
            _visits.TryAdd(visit.CharacterId, visit.PlotId);
    }

    // A home whose interior changed is made live again in the new one.
    public void ForgetDimension(long homeId) => _dimensions.Remove(homeId);

    // Of those to choose from, or a house's shell.
    public HomeInteriorSettings? FindInterior(string? key)
    {
        if (!ShellInteriors.IsShell(key))
            return Settings.HomeInteriors.FirstOrDefault(interior => interior.Key == key);

        var shell = Settings.HouseShells.FirstOrDefault(each => ShellInteriors.KeyOf(each) == key);
        var rooms = Settings.HomeInteriors.FirstOrDefault(interior => interior.Key == Settings.ShellInterior);
        return shell is not null && rooms is not null ? ShellInteriors.Of(shell, rooms, Settings) : null;
    }

    // The home the player stands in now: their dimension is its, and they stand in its interior.
    public bool TryFindHomeHere(OnlinePlayer player, [NotNullWhen(true)] out PlotRecord? home)
    {
        home = null;
        return proximity.TryLocate(player.Id, out var area, out _)
            && _dimensions.TryFind(dimensions.GetCurrentDimension(player.Id), out var live)
            && live.Areas.Contains(area)
            && plots.TryFindPlot(live.HomeId, out home);
    }

    // The dimension a plot's pieces stand in: the main one outside, the home's while it is live, null otherwise.
    public DimensionId? DimensionOf(PlotRecord plot) =>
        !plot.IsHome ? DimensionId.Main : _dimensions.TryFind(plot.Id, out var live) ? live.Dimension : null;

    private HomeDimension? Ensure(PlotRecord home)
    {
        if (_dimensions.TryFind(home.Id, out var live))
            return live;

        if (FindInterior(home.Interior) is not { } interior)
        {
            logger.LogError("[CyrodiilRP] Home #{Home} is the interior '{Interior}', which building.homeInteriors no longer lists.", home.Id, home.Interior);
            return null;
        }

        // One name an interior, so a home chosen anew does not load the cells of the interior it was before
        var name = $"{DimensionPrefix}{home.Id}-{interior.Key}";
        var areas = interior.ListAreas().ToHashSet();
        if (!dimensions.TryFind(name, out var dimension))
            dimension = dimensions.Create(new DimensionOptions { Name = name, Persistent = true, Parent = DimensionId.Main, Areas = areas, Seed = interior.Seed });

        var made = new HomeDimension(home.Id, dimension, areas);
        _dimensions.Put(made);
        logger.LogInformation("[CyrodiilRP] Home #{Home} of plot #{Plot} is live as {Dimension} ({Interior}).", home.Id, home.HomeOf, dimension, interior.Key);
        return made;
    }

    // In through a door on the plot, onto the interior's spot where the game's own door into it puts the player.
    private void Enter(OnlinePlayer player, long characterId, PlotRecord outside, PlotObjectRecord door)
    {
        if (plots.FindHomeOf(outside.Id) is not { } home)
        {
            chat.Notify(player, BuildingText.HomeNotChosen);
            return;
        }

        if (Ensure(home) is not { } live || FindInterior(home.Interior) is not { } interior)
        {
            chat.Notify(player, BuildingText.HomeInteriorGone);
            return;
        }

        var back = WhereTheyStand(player);
        var arrival = ArrivalOf(home, interior, door);
        dimensions.SetPlayerDimension(player.Id, live.Dimension);
        moves.Teleport(player.Id, interior.ListAreas()[0], arrival.Position, arrival.Yaw);
        _trips.Put(characterId, new HomeTrip(home.Id, live.Dimension, live.Areas, HomeTripStage.Entering, door.Id, clock.MonotonicMs, back));
        RememberVisit(characterId, home.Id);
        logger.LogInformation("[CyrodiilRP] {Player} goes into home #{Home} of plot #{Plot} by door piece #{Door}.", player.Ref, home.Id, outside.Id, door.Id);
    }

    // Out where they stood going in, turned round, else onto the plot's door marker, else by its sign.
    private void Leave(OnlinePlayer player, long characterId, PlotRecord home, long doorPieceId, HomeSpot? back)
    {
        if (plots.FindOutside(home) is not { } outside)
        {
            logger.LogError("[CyrodiilRP] Home #{Home} has no plot outside to let {Player} out to.", home.Id, player.Ref);
            return;
        }

        var spot = back is { } stood ? StepAway(stood, doorPieceId) : OutsideSpot(outside, doorPieceId);
        moves.Teleport(player.Id, outside.AreaId, spot.Position, spot.Yaw);
        var areas = FindInterior(home.Interior)?.ListAreas().ToHashSet() ?? [];
        var dimension = _dimensions.TryFind(home.Id, out var live) ? live.Dimension : DimensionId.Main;
        _trips.Put(characterId, new HomeTrip(home.Id, dimension, areas, HomeTripStage.Leaving, doorPieceId, clock.MonotonicMs, back));
        ForgetVisit(characterId);
        logger.LogInformation("[CyrodiilRP] {Player} comes out of home #{Home} at plot #{Plot}.", player.Ref, home.Id, outside.Id);
    }

    private HomeSpot StepAway(HomeSpot stood, long doorPieceId) =>
        plots.TryFindObject(doorPieceId, out var door) ? HomeRules.StepAway(stood, door.Position) : Lifted(stood);

    // Fell through the home after the hold let go (the shell stood late, or not under them): back onto the arrival spot,
    // spared the landing.
    private void CatchFall(OnlinePlayer player, long characterId, AreaId area, Vector3 position, long now)
    {
        if (_held.ContainsKey(characterId) || !_trips.TryFind(characterId, out var trip) || trip.Stage != HomeTripStage.Inside
            || trip.Arrival is not { } arrival || !trip.Areas.Contains(area) || !HomeRules.HasFallen(position, arrival.Position))
            return;

        logger.LogWarning("[CyrodiilRP] {Player} fell through home #{Home} to {Position}: put back on its arrival spot {Arrival}.", player.Ref,
            trip.HomeId, position, arrival.Position);
        _trips.Put(characterId, trip with { SparedUntilMs = now + HomeRules.LandingGraceMs });
        moves.Teleport(player.Id, area, arrival.Position, arrival.Yaw);
    }

    // The plot's door marker nearest the door, else its sign.
    private HomeSpot OutsideSpot(PlotRecord outside, long doorPieceId)
    {
        var onPlot = plots.ListOn(outside.Id);
        var door = onPlot.FirstOrDefault(piece => piece.Id == doorPieceId) ?? onPlot.FirstOrDefault(IsHomeDoor);
        var marker = onPlot.Where(IsMarker).OrderBy(piece => door is null ? 0f : Vector3.DistanceSquared(piece.Position, door.Position)).FirstOrDefault();
        return marker is not null ? Lifted(new HomeSpot(marker.Position, marker.Rotation.Y)) : new HomeSpot(outside.SignPosition, outside.SignYaw);
    }

    // The home's door marker nearest the doorway on the side of the house the door stands (a shell's), else where the game's
    // own door into the interior puts the player; a little over it, to drop onto the floor rather than stand in it.
    private HomeSpot ArrivalOf(PlotRecord home, HomeInteriorSettings interior, PlotObjectRecord? door)
    {
        var target = new HomeSpot(interior.Arrival, interior.ArrivalYaw);
        if (door is not null && interior.Ways.Count > 1 && plots.FindOutside(home) is { } outside && HouseOf(outside, door, interior) is { } house)
        {
            var way = interior.Ways[HomeInteriorRules.WayFor(door.Position, house, interior.Ways)];
            target = new HomeSpot(interior.Arrival + new Vector3(way.ArriveX, way.ArriveY, way.ArriveZ), ShellInteriors.YawOf(way.Heading));
        }

        var marker = plots.ListOn(home.Id).Where(IsMarker).OrderBy(piece => Vector3.DistanceSquared(piece.Position, target.Position)).FirstOrDefault();
        return Lifted(marker is not null ? new HomeSpot(marker.Position, marker.Rotation.Y) : target);
    }

    private static HomeSpot Lifted(HomeSpot spot) => spot with { Position = spot.Position + new Vector3(0f, 0f, HomeRules.ArrivalLift) };

    // The house of the shell standing nearest the door on the plot.
    private HomeBuilding? HouseOf(PlotRecord outside, PlotObjectRecord door, HomeInteriorSettings interior) =>
        plots.ListOn(outside.Id)
            .Select(piece => plots.Pieces.TryFind(piece.Piece, out var found) && HomeInteriorRules.BuildingOf(found, plots.Catalog) is { } name
                && interior.Buildings.Contains(name, StringComparer.OrdinalIgnoreCase)
                    ? new HomeBuilding(name, piece.Position, piece.Rotation.Y)
                    : null)
            .OfType<HomeBuilding>()
            .OrderBy(house => Vector3.DistanceSquared(house.Position, door.Position))
            .FirstOrDefault();

    // Where the character stands, turned round, null out of the world.
    private HomeSpot? WhereTheyStand(OnlinePlayer player) =>
        entities.TryLookup(player.Id, out MainCharacter main) ? new HomeSpot(main.Position, main.Rotation + HomeRules.TurnedAround) : null;

    private bool IsHomeDoor(PlotObjectRecord piece) => plots.Pieces.TryFind(piece.Piece, out var found) && found.HomeDoor;

    private bool IsMarker(PlotObjectRecord piece) => plots.Pieces.TryFind(piece.Piece, out var found) && found.HomeMarker;

    // The interior's own doors lead to the town it stands in: from a home, one into another of its cells is taken, any other
    // is refused and the character is let out to the plot instead.
    [EventHandler(Stage.Validate)]
    public void OnLoadDoor(in LoadDoorRequestedEvent ev, EventContext ctx)
    {
        if (!online.TryGet(ev.Actor.PlayerId, out var player) || player.Character is not { } character
            || !_trips.TryFind(character.Id, out var trip) || trip.Stage != HomeTripStage.Inside
            || !_dimensions.TryFind(trip.HomeId, out var live) || live.Areas.Contains(ev.Area))
            return;

        ctx.Cancel(LoadDoorReject.Refused);
        var homeId = trip.HomeId;
        var characterId = character.Id;
        gameThread.Post(LeaveJob, () =>
        {
            if (player.IsLive && plots.TryFindPlot(homeId, out var home))
                Leave(player, characterId, home, trip.DoorPieceId, trip.Return);
        });
    }

    private void Watch()
    {
        _doors ??= plots.ListHomeDoors();
        var now = clock.MonotonicMs;
        LinkDoors();
        UnlockDoors();
        LetGo(now);
        foreach (var player in online.All)
        {
            if (!player.IsLive || !player.IsPlaying || player.Character is not { } character || !proximity.TryLocate(player.Id, out var area, out var position))
                continue;

            var current = dimensions.GetCurrentDimension(player.Id);
            if (_trips.TryFind(character.Id, out var trip))
            {
                Follow(player, character.Id, trip, area, current, now);
                CatchFall(player, character.Id, area, position, now);
            }
            else if (_visits.TryGetValue(character.Id, out var visited))
            {
                WakeUp(player, character.Id, visited, area);
            }

        }
    }

    // Someone is inside the home, or on the way in or out.
    public bool IsOccupied(long homeId) => _trips.ListIn(homeId).Any();

    // A home whose floor is a mesh of its own (a house's shell) holds whoever comes in still, back where they arrived, until
    // they press a move key, as the shell stands by then (a game stands a solid mesh a moment after a load), or at most for
    // the interior's hold.
    private void OnArrived(OnlinePlayer player, long characterId, long homeId, long doorPieceId, AreaId area, long now)
    {
        if (!plots.TryFindPlot(homeId, out var home) || FindInterior(home.Interior) is not { } interior)
            return;

        var arrival = ArrivalOf(home, interior, plots.TryFindObject(doorPieceId, out var door) ? door : null);
        if (_trips.TryFind(characterId, out var trip))
            _trips.Put(characterId, trip with { Arrival = arrival });
        if (interior.HoldSeconds > 0 && entities.TryLookup(player.Id, out Player held))
        {
            logger.LogInformation("[CyrodiilRP] {Player} came into home #{Home} at {Position}, held at {Arrival}.", player.Ref, home.Id,
                proximity.TryLocate(player.Id, out _, out var position) ? position : null, arrival.Position);
            moves.Teleport(player.Id, area, arrival.Position, arrival.Yaw);
            held.IsFrozen = true;
            _held[characterId] = now + interior.HoldSeconds * MillisecondsPerSecond;
            rpc.SendHomeHeld(player.Id, arrival.Position.X, arrival.Position.Y, arrival.Position.Z);
        }

        callbacks.Raise(ArrivedEvent, Arrived, player, home);
    }

    // A staff member's freeze outlasts the hold.
    private void LetGo(long now)
    {
        foreach (var (characterId, until) in _held.ToList())
        {
            if (now < until)
                continue;

            if (online.All.FirstOrDefault(player => player.Character?.Id == characterId) is { } player)
                Release(player, characterId);
            else
                _held.Remove(characterId);
        }
    }

    private void OnLetGoAsked(PlayerId id)
    {
        if (online.TryGet(id, out var player) && player.Character is { } character)
            Release(player, character.Id);
    }

    private void Release(OnlinePlayer player, long characterId)
    {
        if (!_held.Remove(characterId))
            return;

        if (entities.TryLookup(player.Id, out Player held))
            held.IsFrozen = freezes.IsFrozen(player);
        if (_trips.TryFind(characterId, out var trip))
            _trips.Put(characterId, trip with { SparedUntilMs = clock.MonotonicMs + HomeRules.LandingGraceMs });
    }

    // The server applies every change of health, so a harm refused here is not taken. Healing passes. On the way in or out,
    // held, and a moment after either, a character takes none: the game may drop them before the shell stands.
    [EventHandler(Stage.Validate)]
    public void CheckHarm(in HealthChangedEvent change, EventContext context)
    {
        if (change.Amount < 0 && change.Victim.TryAs(out MainCharacter struck) && online.TryGet(struck.PlayerId, out var player)
            && player.Character is { } character && Spares(character.Id))
            context.Cancel();
    }

    private bool Spares(long characterId) =>
        _trips.TryFind(characterId, out var trip) && HomeRules.Spares(trip, _held.ContainsKey(characterId), clock.MonotonicMs);

    // A house for sale is locked until bought, its doors too: inside a home they open, or nobody could leave by them. A door
    // its builders locked stays locked.
    private void UnlockDoors()
    {
        foreach (var dimension in _dimensions.Live)
        {
            if (!_dimensions.TryFind(dimension, out var home))
                throw new InvalidOperationException($"The live home dimension {dimension} has no home.");
            foreach (var door in entities.Query<Door>().InDimension(dimension))
            {
                if (locks.IsLocked(home.HomeId, door.RefId))
                {
                    // Locked while the home was not live, or loaded unlocked from its save
                    if (!door.IsLocked || door.Level != PlotLockRules.NeedsKeyLevel)
                    {
                        door.IsLocked = true;
                        door.Level = PlotLockRules.NeedsKeyLevel;
                    }
                    continue;
                }

                if (!door.IsLocked)
                    continue;

                door.IsLocked = false;
                if (_unlocked.Add(door.RefId))
                    logger.LogInformation("[CyrodiilRP] Door {RefId:X} of a home in {Dimension} was locked: it is open now.", door.RefId, dimension);
            }
        }
    }

    // E on a door into the home that the game takes as a plain door (an empty room's, or one whose teleport the game did not
    // take): it stays shut, and whoever opened it goes through.
    [EventHandler(Stage.Validate)]
    public void OnDoorOpened(in DoorTransitionEvent ev, EventContext ctx)
    {
        var refId = ev.RefId;
        if (ev.Transition != DoorTransition.Open || ev.Source != DoorTransitionSource.Activation || ev.Actor is not { } actor
            || !online.TryGet(actor.PlayerId, out var player) || player.Character is not { } character
            || (_doors ??= plots.ListHomeDoors()).FirstOrDefault(piece => piece.RefId == refId) is not { } door)
            return;

        ctx.Cancel(DoorTransitionReject.Refused);
        // A locked door into the home lets in only whoever passes it; PlotLocks says it is locked
        if (locks.IsLocked(door.PlotId, refId) && plots.TryFindPlot(door.PlotId, out var doorPlot) && !doorPlot.IsHome
            && !lockPasses.Passes(player.Id, dimensions.GetCurrentDimension(player.Id), refId))
            return;

        var characterId = character.Id;
        gameThread.Post(LeaveJob, () =>
        {
            if (!player.IsLive || !plots.TryFindPlot(door.PlotId, out var plot))
                return;

            if (!plot.IsHome)
                Enter(player, characterId, plot, door);
            else if (_trips.TryFind(characterId, out var trip) && trip.Stage == HomeTripStage.Inside)
                Leave(player, characterId, plot, trip.DoorPieceId, trip.Return);
        });
    }

    // Each home door outside leads to its home's interior as the town's door into it does, or nowhere while the plot has no
    // home. Set again whenever its cell is loaded and it is not so, as a door made before its home was chosen is.
    private void LinkDoors()
    {
        foreach (var door in _doors ?? [])
        {
            if (door.RefId == 0 || !plots.TryFindPlot(door.PlotId, out var plot) || plot.IsHome
                || !refs.TryFind<DoorwaySeedOrigin>(door.RefId, DimensionId.Main, out var origin))
                continue;

            var linked = plots.FindHomeOf(plot.Id) is { } home && FindInterior(home.Interior) is { } interior ? interior.DoorRefId : 0u;
            if (origin.LinkedRefId != linked)
            {
                origin.LinkedRefId = linked;
                logger.LogInformation("[CyrodiilRP] Home door piece #{Piece} ({RefId:X}) of plot #{Plot} now leads to {Linked:X}.", door.Id, door.RefId, plot.Id, linked);
            }
        }
    }

    // Through a home door as a load door: the area behind it is joined in the home's dimension, and the game takes the player
    // there itself.
    [EventHandler(Stage.Apply)]
    public void OnLoadDoorPassed(in LoadDoorRequestedEvent ev, EventContext ctx)
    {
        var refId = ev.RefId;
        if (!online.TryGet(ev.Actor.PlayerId, out var player) || player.Character is not { } character
            || (_doors ??= plots.ListHomeDoors()).FirstOrDefault(piece => piece.RefId == refId) is not { } door
            || !plots.TryFindPlot(door.PlotId, out var plot) || plot.IsHome || plots.FindHomeOf(plot.Id) is not { } home
            || Ensure(home) is not { } live)
            return;

        dimensions.SetPlayerDimension(player.Id, live.Dimension);
        _trips.Put(character.Id, new HomeTrip(home.Id, live.Dimension, live.Areas, HomeTripStage.Entering, door.Id, clock.MonotonicMs, WhereTheyStand(player)));
        RememberVisit(character.Id, home.Id);
        logger.LogInformation("[CyrodiilRP] {Player} goes into home #{Home} of plot #{Plot} through its door piece #{Door}.", player.Ref, home.Id, plot.Id, door.Id);
    }

    private void Follow(OnlinePlayer player, long characterId, HomeTrip trip, AreaId area, DimensionId current, long now)
    {
        var inside = trip.Areas.Contains(area) && current == trip.Dimension;
        switch (trip.Stage)
        {
            case HomeTripStage.Entering when inside:
                _trips.Put(characterId, trip with { Stage = HomeTripStage.Inside, SinceMs = now, SparedUntilMs = now + HomeRules.LandingGraceMs });
                OnArrived(player, characterId, trip.HomeId, trip.DoorPieceId, area, now);
                break;
            case HomeTripStage.Entering when now - trip.SinceMs > HomeRules.TripLastsMs:
                logger.LogWarning("[CyrodiilRP] {Player} never came into home #{Home}: they stay where they are.", player.Ref, trip.HomeId);
                BackToMain(player, characterId);
                break;
            case HomeTripStage.Entering:
                break;
            case HomeTripStage.Inside when !inside:
                // Out some other way: a death, a staff teleport
                BackToMain(player, characterId);
                break;
            case HomeTripStage.Inside:
                break;
            case HomeTripStage.Leaving when !trip.Areas.Contains(area):
                BackToMain(player, characterId);
                break;
            case HomeTripStage.Leaving when now - trip.SinceMs > HomeRules.TripLastsMs && plots.TryFindPlot(trip.HomeId, out var home):
                logger.LogWarning("[CyrodiilRP] {Player} is still in home #{Home} after being let out: let out again.", player.Ref, trip.HomeId);
                Leave(player, characterId, home, trip.DoorPieceId, trip.Return);
                break;
            case HomeTripStage.Leaving:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(trip), trip.Stage, "Not a stage of a trip into a home.");
        }
    }

    // Standing outside the home's interior, where the home's dimension resolves to the main one anyway, so setting it reloads
    // nothing.
    private void BackToMain(OnlinePlayer player, long characterId)
    {
        _trips.Remove(characterId);
        Release(player, characterId);
        ForgetVisit(characterId);
        if (dimensions.GetPlayerDimension(player.Id) != DimensionId.Main)
            dimensions.SetPlayerDimension(player.Id, DimensionId.Main);
    }

    // Back in the game where they left it inside a home: in the main world's copy of that interior, the town's own house,
    // as a join never lands in a home. They are let out to the plot.
    private void WakeUp(OnlinePlayer player, long characterId, long homeId, AreaId area)
    {
        if (!plots.TryFindPlot(homeId, out var home) || FindInterior(home.Interior) is not { } interior || !interior.ListAreas().Contains(area))
        {
            ForgetVisit(characterId);
            return;
        }

        logger.LogInformation("[CyrodiilRP] {Player} came back into the game inside home #{Home}: let out to its plot.", player.Ref, homeId);
        Leave(player, characterId, home, doorPieceId: 0, back: null);
    }

    private void RememberVisit(long characterId, long homeId)
    {
        _visits[characterId] = homeId;
        var at = clock.UtcNow;
        fire.Run(PutVisitJob, () => persistence.Writer.EnqueueAsync(PutVisitJob, (db, ct) => PlotBook.PutVisitAsync(db, characterId, homeId, at, ct)));
    }

    private void ForgetVisit(long characterId)
    {
        if (_visits.Remove(characterId))
            fire.Run(RemoveVisitJob, () => persistence.Writer.EnqueueAsync(RemoveVisitJob, (db, ct) => PlotBook.RemoveVisitAsync(db, characterId, ct)));
    }

    // Whoever is inside a home taken away is let out to its plot's sign before the plot goes too (Plots takes the home away
    // first), and its dimension is forgotten. Its save stays.
    private void OnPlotRemoved(PlotRecord plot)
    {
        if (!plot.IsHome)
            return;

        var outside = plots.FindOutside(plot);
        foreach (var characterId in _trips.ListIn(plot.Id))
        {
            if (outside is not null && _trips.TryFind(characterId, out var trip)
                && online.All.FirstOrDefault(player => player.Character?.Id == characterId) is { IsLive: true } player)
            {
                moves.Teleport(player.Id, outside.AreaId, outside.SignPosition, outside.SignYaw);
                _trips.Put(characterId, trip with { Stage = HomeTripStage.Leaving, DoorPieceId = 0, SinceMs = clock.MonotonicMs });
                continue;
            }

            _trips.Remove(characterId);
        }

        _dimensions.Remove(plot.Id);
    }
}
