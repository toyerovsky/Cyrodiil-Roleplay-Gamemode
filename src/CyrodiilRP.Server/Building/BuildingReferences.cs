using System.Numerics;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Movement;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Spawners;
using OblivionMP.SDK.Serverside.World;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Building;

// The pieces that are the game's own objects: furniture to sit on or sleep in, containers to open and doors to swing, made
// by the server in the cell they stand in under a ref id of its own, and kept by that cell's save. The server holds a
// cell's objects only while a player is near it, so one whose piece went while its cell was not loaded is a stray: kept
// in the database and taken away once the cell loads. Update thread only.
[Service]
internal sealed partial class BuildingReferences(
    IEntities entities,
    WorldRefs refs,
    ServerRefIds refIds,
    Plots plots,
    Homes homes,
    Proximity proximity,
    Persistence persistence,
    Fire fire,
    Timers timers,
    SystemClock clock,
    ILogger logger)
{
    private const string StraysJob = "building.strays";
    private const string LoadStraysJob = "building.load_strays";
    private const string StrandJob = "building.strand";
    private const string UnstrandJob = "building.unstrand";

    // A stray waited for this long is dropped: its cell was taken away, or the object some other way.
    private static readonly TimeSpan StrayKept = TimeSpan.FromDays(30);

    // The strays to take away once their cell loads.
    private readonly HashSet<uint> _strays = [];

    private void Start()
    {
        plots.Loaded += SweepDoors;
        fire.Run(LoadStraysJob, LoadStraysAsync);
        timers.RunEvery(StraysJob, BuildingRules.LookEvery, TakeAwayStrays);
    }

    private void Stop() => plots.Loaded -= SweepDoors;

    private async Task LoadStraysAsync()
    {
        List<long> stored;
        try
        {
            stored = await persistence.Writer.EnqueueAsync(LoadStraysJob, (db, ct) => PlotBook.TakeStraysAsync(db, clock.UtcNow - StrayKept, ct));
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The building's strays could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, BuildingRules.LoadRetry.TotalSeconds);
            timers.RunAfter(LoadStraysJob, BuildingRules.LoadRetry, () => fire.Run(LoadStraysJob, LoadStraysAsync));
            return;
        }

        foreach (var refId in stored)
            _strays.Add((uint)refId);
    }

    private void TakeAwayStrays()
    {
        if (_strays.Count == 0)
            return;

        // A ref id a piece holds again is that piece's object, never the stray's
        var held = plots.ListRefIds();
        foreach (var refId in _strays.ToList())
        {
            var heldAgain = held.Contains(refId);
            if (!heldAgain && !TryDelete(refId))
                continue;

            _strays.Remove(refId);
            if (heldAgain)
                logger.LogWarning("[CyrodiilRP] The building's stray {RefId:X} is held by a piece again: it stays.", refId);
            else
                logger.LogInformation("[CyrodiilRP] The building's stray {RefId:X} is taken away now its cell is loaded.", refId);
            fire.Run(UnstrandJob, () => persistence.Writer.EnqueueAsync(UnstrandJob, (db, ct) => PlotBook.RemoveStrayAsync(db, refId, ct)));
        }
    }

    // The building's objects that no piece holds within reach of the staff member: made by the server, of a form a piece
    // of the catalogue stands as, in the area the staff member is in. Left by a piece that went before the server kept
    // strays. Null when the staff member is not in the world.
    public int? SweepNear(OnlinePlayer staff, float reach)
    {
        if (!proximity.TryLocate(staff.Id, out var area, out var position))
            return null;

        var forms = plots.Pieces.All.Where(piece => piece.Object != PieceObject.Mesh).Select(piece => (NetworkFormId)new FormId(piece.FormId)).ToHashSet();
        var held = plots.ListRefIds();
        var loose = new List<uint>();
        void Look(uint refId, NetworkFormId baseId, EntityHandle entity)
        {
            if (ServerRefIds.IsServerMade(refId) && forms.Contains(baseId) && !held.Contains(refId) && entity.TryAs<Transform>(out var transform)
                && Vector3.Distance(transform.Position, position) <= reach && IsIn(entity, area))
                loose.Add(refId);
        }

        foreach (var furniture in entities.Query<Furniture>())
            Look(furniture.RefId, furniture.BaseId, EntityHandle.Of(furniture));
        foreach (var container in entities.Query<Container>())
            Look(container.RefId, container.BaseId, EntityHandle.Of(container));
        foreach (var door in entities.Query<Door>())
            Look(door.RefId, door.BaseId, EntityHandle.Of(door));

        foreach (var refId in loose)
        {
            logger.LogWarning("[CyrodiilRP] The building's object {RefId:X} near {Staff} was held by no piece: it is taken away.", refId, staff.Ref);
            TryDelete(refId);
        }

        return loose.Count;
    }

    private bool IsIn(EntityHandle entity, AreaId area) =>
        entity.TryAs<Furniture>(out var furniture) ? entities.TryGetScope(furniture, out Area at) && at.FullAreaId.Area == area
        : entity.TryAs<Container>(out var container) ? entities.TryGetScope(container, out Area inside) && inside.FullAreaId.Area == area
        : entity.TryAs<Door>(out var door) && entities.TryGetScope(door, out Area by) && by.FullAreaId.Area == area;

    // A door taken away before Delete knew doors stayed in its cell's save with no piece to hold it: a door the server made
    // of a door the catalogue lists, that no piece holds, goes.
    private void SweepDoors(IReadOnlySet<uint> held)
    {
        var doorForms = plots.Pieces.All.Where(piece => piece.Object == PieceObject.Door)
            .Select(piece => (NetworkFormId)new FormId(piece.FormId))
            .ToHashSet();
        var loose = new List<Door>();
        foreach (var door in entities.Query<Door>())
        {
            if (ServerRefIds.IsServerMade(door.RefId) && doorForms.Contains(door.BaseId) && !held.Contains(door.RefId))
                loose.Add(door);
        }

        foreach (var door in loose)
        {
            logger.LogWarning("[CyrodiilRP] Door {RefId:X} was the building's, but no piece holds it any more: it is taken away.", door.RefId);
            entities.Delete(door);
        }
    }

    // An entity's Rotation is the game's heading less 90 degrees, which is how a character's pawn faces. An object's actor
    // faces its heading itself (its mesh is the old model with Y flipped), so it stood a quarter turn off the preview of the
    // same blueprint: the object is given the piece's yaw less 90.
    private const float ObjectYawOffset = -90f;

    // The ref id of the object made, 0 when no cell there is loaded to make it in.
    public uint Create(Piece piece, OnlinePlayer near, Vector3 position, float yaw)
    {
        if (!TryFindCell(near, position, out var cell))
            return 0;

        var refId = refIds.Next();
        switch (piece.Object)
        {
            case PieceObject.Furniture:
                var furniture = entities.Create<Furniture>(cell, cell.MasterClient);
                furniture.RefId = refId;
                furniture.BaseId = new FormId(piece.FormId);
                furniture.Position = position;
                furniture.Rotation = yaw + ObjectYawOffset;
                break;
            case PieceObject.Container:
                var container = entities.Create<Container>(cell, cell.MasterClient);
                container.RefId = refId;
                container.BaseId = new FormId(piece.FormId);
                container.Position = position;
                container.Rotation = yaw + ObjectYawOffset;
                break;
            case PieceObject.Door:
                var door = entities.Create<Door>(cell, cell.MasterClient);
                door.RefId = refId;
                door.BaseId = new FormId(piece.FormId);
                door.Position = position;
                door.Rotation = yaw + ObjectYawOffset;
                break;
            case PieceObject.Mesh:
                throw new ArgumentOutOfRangeException(nameof(piece), piece.Object, "A mesh is no object of the game's.");
            default:
                throw new ArgumentOutOfRangeException(nameof(piece), piece.Object, "Not what a piece stands as.");
        }

        return refId;
    }

    // The architect is refused a move past the cells loaded around the piece before it is kept, so one here is a bug.
    public void Move(PlotObjectRecord piece, Vector3 position, float yaw)
    {
        if (!TryFindEntity(piece.RefId, out var entity) || !entity.TryAs<Transform>(out var transform) || !entities.TryGetScope(entity, out Area area))
        {
            logger.LogWarning("[CyrodiilRP] Piece #{Piece} moved, but its game object {RefId:X} is not in the world to move.", piece.Id, piece.RefId);
            return;
        }

        if (!MoveRules.IsWithinLoaded(area.FullAreaId.Area, transform.Position, area.FullAreaId.Area, position))
        {
            logger.LogError("[CyrodiilRP] Piece #{Piece} would go from {From} to {To}, past the cells loaded around it: its game object {RefId:X} stays.",
                piece.Id, transform.Position, position, piece.RefId);
            return;
        }

        transform.Position = position;
        transform.Rotation = yaw + ObjectYawOffset;
    }

    // True when it went at once, false when its cell is not loaded: it goes once it is (a stray).
    public bool Delete(uint refId)
    {
        if (TryDelete(refId))
            return true;

        if (_strays.Add(refId))
        {
            logger.LogInformation("[CyrodiilRP] The building's object {RefId:X} is in a cell not loaded: it goes once the cell is.", refId);
            var at = clock.UtcNow;
            fire.Run(StrandJob, () => persistence.Writer.EnqueueAsync(StrandJob, (db, ct) => PlotBook.AddStraysAsync(db, [refId], at, ct)));
        }

        return false;
    }

    private bool TryDelete(uint refId)
    {
        if (!TryFindEntity(refId, out var entity))
            return false;

        if (entity.TryAs<Furniture>(out var furniture))
            return entities.Delete(furniture);

        if (entity.TryAs<Container>(out var container))
            return entities.Delete(container);

        if (entity.TryAs<Door>(out var door))
            return entities.Delete(door);

        logger.LogError("[CyrodiilRP] Ref {RefId:X} of a piece is no furniture, container or door, and stays.", refId);
        return false;
    }

    public bool Exists(uint refId) => TryFindEntity(refId, out _);

    // A ref id the server made is its alone, so it is looked for in the main world and every home live.
    private bool TryFindEntity(uint refId, out EntityHandle entity)
    {
        entity = default;
        foreach (var dimension in homes.LiveDimensions.Prepend(DimensionId.Main))
        {
            if (!refs.TryFind<Transform>(refId, dimension, out var found))
                continue;

            entity = EntityHandle.Of(found);
            return true;
        }

        return false;
    }

    // The exterior cell the spot is in, or the one the architect stands in (an interior, or a cell not loaded).
    private bool TryFindCell(OnlinePlayer near, Vector3 position, out Cell cell)
    {
        cell = default;
        if (!entities.TryLookup(near.Id, out MainCharacter main) || !entities.TryGetScope(main, out Area area))
            return false;

        var outside = new FullCellId(area.FullAreaId, GameSpace.ToExteriorCell(position));
        if (entities.TryLookup(outside, out cell) && cell.MasterClient != PlayerId.Invalid)
            return true;

        // Just after a load the character's cell is not known yet
        if (main.As<ParentCell>().Kind == ParentCellKind.Unknown)
            return false;

        return entities.TryLookup(main.As<ParentCell>().ToFullCellId(area.FullAreaId), out cell) && cell.MasterClient != PlayerId.Invalid;
    }
}
