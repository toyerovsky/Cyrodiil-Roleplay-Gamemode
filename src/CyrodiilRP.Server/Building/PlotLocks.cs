using System.Numerics;
using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Interactions;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Serverside.World;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Dimensions;
using ReadyM.SDK.Server.Entities;
using ReadyM.SDK.Server.Events;

namespace CyrodiilRP.Server.Building;

// Containers and doors locked on a plot, or inside its home, with the game's own lock: nobody gets through it but those
// who may build on the plot, whose games are given a pass (ILockPasses) and show it unlocked. Locked and unlocked from the
// G wheel, the nearest one within reach. The refusals below stand behind the lock for a game that opens it anyway.
[Service]
internal sealed partial class PlotLocks(
    Plots plots, Homes homes, PlotAccess access, PlotLockRegistry locks, ILockPasses passes, IServerEvents serverEvents, WorldRefs refs,
    IEntities entities, IDimensions dimensions, OnlinePlayers online, Proximity proximity, SelfMenu self, RpChat chat, Persistence persistence,
    Fire fire, SystemClock clock, ILogger logger)
{
    private const string WriteJob = "locks.write";

    private const string LockOption = "self.lock";
    private const string UnlockOption = "self.unlock";
    private const int LockOrder = 37;

    private void Start()
    {
        serverEvents.OnPlayerJoinedArea += OnJoinedArea;
        self.Add(new SelfOption
        {
            Id = LockOption,
            Label = BuildingText.LockOption,
            Icon = WheelIcons.Door,
            Order = LockOrder,
            State = player => OptionState.OpenIf(FindAhead(player) is { Locked: false, MayLock: true }),
            Run = player => Set(player, true),
        });
        self.Add(new SelfOption
        {
            Id = UnlockOption,
            Label = BuildingText.UnlockOption,
            Icon = WheelIcons.Door,
            Order = LockOrder,
            State = player => OptionState.OpenIf(FindAhead(player) is { Locked: true, MayLock: true }),
            Run = player => Set(player, false),
        });
    }

    [EventHandler(Stage.Validate)]
    public void CheckContainer(in ContainerOpenEvent ev, EventContext ctx)
    {
        if (refs.TryFindContainer(ev.RefId, ctx.Dimension, out var container) && Refuses(ctx.Origin, ev.RefId, container.Position))
            ctx.Cancel(ContainerOpenReject.Refused);
    }

    // The container's menu shows its things until the refusal comes: taking one is refused on its own.
    [EventHandler(Stage.Validate)]
    public void CheckTake(in ItemTransferEvent transfer, EventContext ctx)
    {
        if (transfer.From.Kind == ItemHolderKind.Container && refs.TryFindContainer(transfer.From.RefId, ctx.Dimension, out var container)
            && Refuses(ctx.Origin, transfer.From.RefId, container.Position))
            ctx.Cancel();
    }

    [EventHandler(Stage.Validate)]
    public void CheckDoor(in DoorTransitionEvent ev, EventContext ctx)
    {
        if (ev.Transition == DoorTransition.Open && ev.Actor is not null && refs.TryFindDoor(ev.RefId, ctx.Dimension, out var door)
            && Refuses(ctx.Origin, ev.RefId, door.Position))
            ctx.Cancel(DoorTransitionReject.Refused);
    }

    [EventHandler(Stage.Validate)]
    public void CheckLoadDoor(in LoadDoorRequestedEvent ev, EventContext ctx)
    {
        if (refs.TryFindDoor(ev.RefId, ctx.Dimension, out var door) && Refuses(ctx.Origin, ev.RefId, door.Position))
            ctx.Cancel(LoadDoorReject.Refused);
    }

    private bool Refuses(PlayerId origin, uint refId, Vector3 at)
    {
        if (!online.TryGet(origin, out var player) || PlotOf(player, at) is not { } plot)
            return false;
        if (PlotLockRules.MayPass(locks.IsLocked(plot.Id, refId), access.MayBuild(player, plot), plot.IsHome))
            return false;

        chat.Notify(player, BuildingText.Locked);
        logger.LogInformation("[CyrodiilRP] locks: {Player} refused {RefId:X8}, locked on plot {Plot}.", player.Id, refId, plot.Id);
        return true;
    }

    // The home the player stands in, else the plot outside under the spot.
    private PlotRecord? PlotOf(OnlinePlayer player, Vector3 at) =>
        homes.TryFindHomeHere(player, out var home) ? home
        : proximity.TryLocate(player.Id, out var area, out _) ? plots.FindAt(area, at) : null;

    private PlotLockTarget? FindAhead(OnlinePlayer player)
    {
        if (!proximity.TryLocate(player.Id, out var area, out var position))
            return null;

        var dimension = dimensions.GetCurrentDimension(player.Id);
        var candidates = new List<PlotLockTarget>();
        foreach (var container in entities.Query<Container>().InDimension(dimension))
            Add(candidates, player, area, dimension, EntityHandle.Of(container), container.RefId, container.Position, position);
        foreach (var door in entities.Query<Door>().InDimension(dimension))
            Add(candidates, player, area, dimension, EntityHandle.Of(door), door.RefId, door.Position, position);

        return PlotLockRules.Nearest(candidates, target => target.Position, position);
    }

    private void Add(List<PlotLockTarget> candidates, OnlinePlayer player, AreaId area, DimensionId dimension, EntityHandle entity, uint refId,
        Vector3 at, Vector3 position)
    {
        if (Vector3.Distance(at, position) > PlotLockRules.Reach || !refs.IsInArea(entity, area) || PlotOf(player, at) is not { } plot)
            return;
        candidates.Add(new PlotLockTarget(plot, entity, dimension, refId, at, locks.IsLocked(plot.Id, refId), access.MayBuild(player, plot)));
    }

    private void Set(OnlinePlayer player, bool locked)
    {
        if (FindAhead(player) is not { MayLock: true } target || player.Character is not { } character)
        {
            chat.Notify(player, BuildingText.LockNothingNear);
            return;
        }

        if (!target.Entity.TryAs<LockState>(out _))
        {
            logger.LogError("[CyrodiilRP] locks: {RefId:X8} on plot {Plot} has no lock of the game's to set.", target.RefId, target.Plot.Id);
            return;
        }

        var group = GroupOf(target);
        foreach (var thing in group)
            Apply(thing, locked, character.Id);

        chat.Notify(player, locked ? BuildingText.LockedNow : BuildingText.UnlockedNow);
        logger.LogInformation("[CyrodiilRP] locks: {Player} {Change} {RefId:X8} on plot {Plot}, {Count} in all.", player.Id, locked ? "locked" : "unlocked",
            target.RefId, target.Plot.Id, group.Count);
    }

    // A home's doors lock as one, the ones on the plot outside and the ones inside; anything else alone.
    private List<PlotLockThing> GroupOf(PlotLockTarget target)
    {
        if (!IsHomeDoor(target.Plot, target.RefId))
            return [new PlotLockThing(target.Plot, target.RefId)];

        var outside = target.Plot.IsHome ? plots.FindOutside(target.Plot) : target.Plot;
        var home = outside is null ? null : plots.FindHomeOf(outside.Id);
        return new[] { outside, home }.OfType<PlotRecord>()
            .SelectMany(plot => plots.ListOn(plot.Id).Where(piece => IsHomeDoor(plot, piece.RefId)).Select(piece => new PlotLockThing(plot, piece.RefId)))
            .ToList();
    }

    private bool IsHomeDoor(PlotRecord plot, uint refId) =>
        refId != 0 && plots.ListOn(plot.Id).FirstOrDefault(piece => piece.RefId == refId) is { } placed
        && plots.Pieces.TryFind(placed.Piece, out var piece) && piece.HomeDoor;

    // The game's lock of the thing where it is loaded (a home's while the home is live; Homes locks it when it goes live),
    // the passes of whoever is there, and the row.
    private void Apply(PlotLockThing thing, bool locked, long characterId)
    {
        if (homes.DimensionOf(thing.Plot) is { } dimension && refs.TryFind<LockState>(thing.RefId, dimension, out var lockState))
        {
            lockState.IsLocked = locked;
            lockState.Level = PlotLockRules.NeedsKeyLevel;
            // A door locked while it stands open stays open in every game until it loads again, and lets anyone through
            if (locked && refs.TryFind<Doorway>(thing.RefId, dimension, out var doorway) && doorway.IsOpen)
                doorway.IsOpen = false;
            foreach (var other in online.All.Where(other => other.IsLive && other.IsPlaying))
                Pass(other, thing.Plot, dimension, thing.RefId, locked);
        }

        var key = new PlotLockKey(thing.Plot.Id, thing.RefId);
        if (locked)
        {
            locks.Add(key);
            var row = new PlotLock { PlotId = key.PlotId, RefId = key.RefId, LockedByCharacterId = characterId, LockedAt = clock.UtcNow };
            fire.Run(WriteJob, () => persistence.Writer.EnqueueAsync(WriteJob, (db, ct) => PlotLockBook.LockAsync(db, row, ct)));
        }
        else
        {
            locks.Remove(key);
            fire.Run(WriteJob, () => persistence.Writer.EnqueueAsync(WriteJob, (db, ct) => PlotLockBook.UnlockAsync(db, key.PlotId, key.RefId, ct)));
        }
    }

    // Every lock of the world the player joins an area in: a pass while they may build on its plot, none once they may not.
    private void OnJoinedArea(PlayerId playerId, FullAreaId area)
    {
        if (!online.TryGet(playerId, out var player) || !player.IsPlaying)
            return;

        foreach (var key in locks.All.ToList())
        {
            if (plots.TryFindPlot(key.PlotId, out var plot) && homes.DimensionOf(plot) == area.Dimension)
                Pass(player, plot, area.Dimension, key.RefId, locked: true);
        }
    }

    private void Pass(OnlinePlayer player, PlotRecord plot, DimensionId dimension, uint refId, bool locked)
    {
        if (locked && PlotLockRules.MayPass(locked, access.MayBuild(player, plot), plot.IsHome))
            passes.Grant(player.Id, dimension, refId);
        else
            passes.Revoke(player.Id, dimension, refId);
    }
}
