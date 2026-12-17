using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using ReadyM.Api.Idents;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// The plots and the pieces on them: every change is written first and kept in memory after, so a restart reads back
// what players saw. What shows them (the props in the world, architect mode) follows PlotsChanged and PiecesChanged. A
// database that is not up yet only keeps the plots away until it is.
[Service]
internal sealed partial class Plots(
    Persistence persistence,
    RpConfig config,
    Callbacks callbacks,
    Fire fire,
    Timers timers,
    SystemClock clock,
    ILogger logger)
{
    private const string LoadJob = "plots.load";
    private const string AddPlotJob = "plots.add_plot";
    private const string RemovePlotJob = "plots.remove_plot";
    private const string AddObjectJob = "plots.add_object";
    private const string MoveObjectJob = "plots.move_object";
    private const string SaleJob = "plots.sale";
    private const string SetRefJob = "plots.set_ref";
    private const string RemoveObjectJob = "plots.remove_object";
    private const string MoveObjectsJob = "plots.move_objects";
    private const string SetCollisionJob = "plots.set_collision";
    private const string RemoveObjectsJob = "plots.remove_objects";
    private const string MoveSignJob = "plots.move_sign";
    private const string BreakApartJob = "plots.break_apart";
    private const string PlotsChangedEvent = "plots.plots_changed";
    private const string PiecesChangedEvent = "plots.pieces_changed";
    private const string PlotRemovedEvent = "plots.plot_removed";
    private const string LoadedEvent = "plots.loaded";
    private const string BuyJob = "plots.buy";
    private const string AddBuilderJob = "plots.add_builder";
    private const string RemoveBuilderJob = "plots.remove_builder";
    private const string ShareJob = "plots.share";
    private const string OwnerJob = "plots.set_owner";
    private const string TermsJob = "plots.set_terms";
    private const string AddHomeJob = "plots.add_home";
    private const string InteriorJob = "plots.set_interior";


    private readonly PlotRegistry _plots = new();
    private readonly PlotObjectRegistry _objects = new();
    private readonly PlotBuilderRegistry _builders = new();
    private PieceRegistry? _pieces;

    // The asset catalog's props, read off the update thread as the mod starts: null until then, or when they could not be.
    private Task<PropCatalog>? _reading;
    private PropCatalog? _catalog;

    // The area whose plots changed (one added, taken away, bought, its sign moved), or were read at start.
    public event Action<AreaId>? PlotsChanged;

    // The pieces one change placed, changed or took away on a plot.
    public event Action<PiecesChange>? PiecesChanged;

    public event Action<PlotRecord>? PlotRemoved;

    // The plots and their pieces were read from the database: the ref ids of the game's objects the pieces are.
    public event Action<IReadOnlySet<uint>>? Loaded;

    public BuildingSettings Settings => config.Building;

    public PieceRegistry Pieces => _pieces ??= new PieceRegistry(config.Building.ListPieces());

    public PropCatalog? Catalog => _catalog;

    // The plots outside: homes are found by theirs.
    public IReadOnlyCollection<PlotRecord> All => _plots.All;

    public bool TryFindPlot(long id, [NotNullWhen(true)] out PlotRecord? plot) => _plots.TryFind(id, out plot);

    public PlotRecord? FindHomeOf(long plotId) => _plots.FindHomeOf(plotId);

    // The plot whose owner and builders a plot's are: its plot outside for a home, itself otherwise. Null when a home's plot
    // outside is gone (it goes with it).
    public PlotRecord? FindOutside(PlotRecord plot) =>
        plot.HomeOf is { } outside ? _plots.TryFind(outside, out var found) ? found : null : plot;

    public bool TryFindObject(long id, [NotNullWhen(true)] out PlotObjectRecord? piece) => _objects.TryFind(id, out piece);

    public IReadOnlyList<PlotRecord> ListIn(AreaId area) => _plots.ListIn(area);

    public IReadOnlyList<PlotObjectRecord> ListOn(long plotId) => _objects.ListOn(plotId);

    public int CountOn(long plotId) => _objects.CountOn(plotId);

    // Every door into a home placed, outside on its plot or in a home.
    public IReadOnlyList<PlotObjectRecord> ListHomeDoors() =>
        _objects.ListWhere(piece => Pieces.TryFind(piece.Piece, out var found) && found.HomeDoor);

    // Every piece on every plot of the server.
    public int CountAll => _objects.Count;

    // The game's objects the pieces are, by ref id.
    public IReadOnlySet<uint> ListRefIds() => _objects.ListRefIds();

    public bool IsBuilder(long plotId, long characterId) => _builders.IsBuilder(plotId, characterId);

    public IReadOnlyList<PlotBuilderRecord> ListBuilders(long plotId) => _builders.ListOn(plotId);

    // False when the character builds there already.
    public async Task<bool> AddBuilderAsync(PlotRecord plot, long characterId, string name)
    {
        if (_builders.IsBuilder(plot.Id, characterId))
            return false;

        var added = await persistence.Writer.EnqueueAsync(AddBuilderJob, (db, ct) => PlotBook.AddBuilderAsync(db, plot.Id, characterId, clock.UtcNow, ct));
        if (added && _plots.TryFind(plot.Id, out _))
            _builders.Put(new PlotBuilderRecord(plot.Id, characterId, name));
        return added;
    }

    // False when the character did not build there.
    public async Task<bool> RemoveBuilderAsync(PlotRecord plot, long characterId)
    {
        var removed = await persistence.Writer.EnqueueAsync(RemoveBuilderJob, (db, ct) => PlotBook.RemoveBuilderAsync(db, plot.Id, characterId, ct));
        _builders.Remove(plot.Id, characterId);
        return removed;
    }

    // Null: nobody owns it. Sharing with a faction was the owner's, so it ends with them. Null back when the plot was gone.
    public async Task<PlotRecord?> SetOwnerAsync(PlotRecord plot, long? characterId)
    {
        var written = await persistence.Writer.EnqueueAsync(OwnerJob, (db, ct) => PlotBook.SetOwnerAsync(db, plot.Id, characterId, ct));
        var newOwner = characterId != plot.OwnerCharacterId;
        if (written && newOwner)
            await persistence.Writer.EnqueueAsync(ShareJob, (db, ct) => PlotBook.SetSharedWithFactionAsync(db, plot.Id, false, ct));
        if (!written || !_plots.TryFind(plot.Id, out var current))
            return null;

        var now = current with
        {
            OwnerCharacterId = characterId,
            SharedWithFaction = !newOwner && current.SharedWithFaction,
            ForSale = characterId is null && current.ForSale,
        };
        _plots.Replace(now);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, now.AreaId);
        return now;
    }

    // Null when the plot was gone already.
    public async Task<PlotRecord?> SetTermsAsync(PlotRecord plot, PlotTerms terms)
    {
        if (!await persistence.Writer.EnqueueAsync(TermsJob, (db, ct) => PlotBook.SetTermsAsync(db, plot.Id, terms, ct)) || !_plots.TryFind(plot.Id, out var current))
            return null;

        var now = current with
        {
            Kind = terms.Kind,
            Price = terms.Price,
            WeeklyTax = terms.WeeklyTax,
            Box = current.Box with { Height = terms.Height },
            ForSale = terms.ForSale,
        };
        _plots.Replace(now);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, now.AreaId);
        return now;
    }

    // Null when the plot was gone already.
    public async Task<PlotRecord?> ShareWithFactionAsync(PlotRecord plot, bool shared)
    {
        var written = await persistence.Writer.EnqueueAsync(ShareJob, (db, ct) => PlotBook.SetSharedWithFactionAsync(db, plot.Id, shared, ct));
        if (!written || !_plots.TryFind(plot.Id, out var current))
            return null;

        var now = current with { SharedWithFaction = shared };
        _plots.Replace(now);
        return now;
    }

    public PlotRecord? FindAt(AreaId area, Vector3 position) => _plots.FindAt(area, position.X, position.Y);

    public bool Overlaps(AreaId area, PlotBox box) => _plots.Overlaps(area, box);

    public int CountOwnedBy(long characterId) => _plots.CountOwnedBy(characterId);

    // The plot written to the character if it is still for sale: false when another bought it first or it is gone.
    // From whoever had it up for sale as the plot was read (nobody, or its owner): false when it was sold or taken off sale
    // meanwhile. The builders and the faction's share were the seller's, so they go.
    public async Task<bool> BuyAsync(PlotRecord plot, long characterId)
    {
        var seller = plot.OwnerCharacterId;
        var bought = await persistence.Writer.EnqueueAsync(BuyJob, (db, ct) => PlotBook.BuyAsync(db, plot.Id, seller, characterId, ct));
        if (!bought || !_plots.TryFind(plot.Id, out var current))
            return false;

        _builders.RemovePlot(plot.Id);
        _plots.Replace(current with { OwnerCharacterId = characterId, ForSale = false, SharedWithFaction = false });
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, plot.AreaId);
        return true;
    }

    // The owner offers their plot at the price, or takes it off sale: null when it is not theirs (any more).
    public async Task<PlotRecord?> SetSaleAsync(PlotRecord plot, long ownerCharacterId, bool forSale, int price)
    {
        var written = await persistence.Writer.EnqueueAsync(SaleJob, (db, ct) => PlotBook.SetSaleAsync(db, plot.Id, ownerCharacterId, forSale, price, ct));
        if (!written || !_plots.TryFind(plot.Id, out var current))
            return null;

        var now = current with { ForSale = forSale, Price = price };
        _plots.Replace(now);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, now.AreaId);
        return now;
    }

    private void Start()
    {
        _reading = Task.Run(PropCatalog.ReadShipped);
        Load();
    }

    // The props of every plot that come from the asset catalog, each once. A key the catalog lost is logged where the
    // pieces are shown (BuildingProps).
    public IReadOnlyList<Piece> ListPropsInUse() =>
        _objects.ListPieceKeys().Where(PropKeys.IsProp).Select(key => Pieces.TryFind(key, out var piece) ? piece : null).OfType<Piece>().ToList();

    private void Load() => fire.Run(LoadJob, LoadAsync);

    private async Task LoadAsync()
    {
        List<Plot> plots;
        List<PlotObject> objects;
        List<PlotBuilderName> builders;
        try
        {
            plots = await persistence.Reader.RunAsync(PlotBook.LoadPlotsAsync);
            objects = await persistence.Reader.RunAsync(PlotBook.LoadObjectsAsync);
            builders = await persistence.Reader.RunAsync(PlotBook.LoadBuildersAsync);
        }
        catch (Exception exception) when (DatabaseFailures.Is(exception))
        {
            logger.LogWarning("[CyrodiilRP] The plots could not be read ({Problem}), trying again in {Seconds} s.",
                exception.GetBaseException().Message, BuildingRules.LoadRetry.TotalSeconds);
            timers.RunAfter(LoadJob, BuildingRules.LoadRetry, Load);
            return;
        }

        await AddCatalogAsync();
        _plots.Load(plots.Select(ToRecord));
        _objects.Load(objects.Select(ToRecord), id => _plots.TryFind(id, out _));
        _builders.Load(builders.Select(row => new PlotBuilderRecord(row.PlotId, row.CharacterId, row.Name)));

        // Players who came while the database was not up see the plots of their area now.
        foreach (var area in plots.Select(p => new AreaId(p.Area)).Distinct())
            callbacks.Raise(PlotsChangedEvent, PlotsChanged, area);

        callbacks.Raise(LoadedEvent, Loaded, _objects.ListRefIds());
    }

    // Before the plots are read in, so a placed prop's key is found when they are shown.
    private async Task AddCatalogAsync()
    {
        if (_catalog is not null || _reading is null)
            return;

        try
        {
            _catalog = await _reading;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "[CyrodiilRP] The asset catalog's props could not be read: architect mode cannot search them.");
            _reading = null;
            return;
        }

        Pieces.AddProps(_catalog.Props.All.Select(prop => prop.Piece));
        logger.LogInformation("[CyrodiilRP] The asset catalog: {Count} props of game build {Game}.", _catalog.Props.All.Count, _catalog.Props.Game);
    }

    public async Task<PlotRecord> AddPlotAsync(string area, PlotBox box, PlotKind kind, int price, int weeklyTax, Vector3 sign, float signYaw, string madeByRef)
    {
        var row = new Plot
        {
            Area = area,
            FirstTileX = box.FirstTileX,
            FirstTileY = box.FirstTileY,
            Width = box.Width,
            Depth = box.Depth,
            GroundZ = box.GroundZ,
            Height = box.Height,
            Kind = kind,
            Price = price,
            WeeklyTax = weeklyTax,
            SignX = sign.X,
            SignY = sign.Y,
            SignZ = sign.Z,
            SignYaw = signYaw,
            MadeByRef = madeByRef,
            MadeAt = clock.UtcNow,
        };
        var id = await persistence.Writer.EnqueueAsync(AddPlotJob, (db, ct) => PlotBook.AddPlotAsync(db, row, ct));
        var plot = ToRecord(row) with { Id = id };
        _plots.Add(plot);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, plot.AreaId);
        return plot;
    }

    // A piece taken apart into its parts, in one write: null when it was gone already, the parts placed otherwise.
    // What was paid for the piece goes with its first part, so taking every part away gives back what the piece would.
    public async Task<IReadOnlyList<PlotObjectRecord>?> BreakApartAsync(PlotRecord plot, PlotObjectRecord piece, IReadOnlyList<PiecePart> parts,
        string placedByRef)
    {
        var now = clock.UtcNow;
        var rows = parts.Select((part, index) => new PlotObject
        {
            PlotId = plot.Id,
            Piece = part.Piece.Key,
            X = part.Position.X,
            Y = part.Position.Y,
            Z = part.Position.Z,
            Pitch = part.Rotation.X,
            Yaw = part.Rotation.Y,
            Roll = part.Rotation.Z,
            State = PlotObjectState.Built,
            Collides = part.Piece.Collides,
            PlacedByRef = placedByRef,
            PlacedAt = now,
            Paid = index == 0 ? piece.Paid.Format() : string.Empty,
        }).ToList();
        var replaced = await persistence.Writer.EnqueueAsync(BreakApartJob, (db, ct) => PlotBook.ReplaceObjectAsync(db, piece.Id, rows, ct));
        if (!replaced)
            return null;

        _objects.Remove(piece.Id);
        var placed = rows.Select(ToRecord).ToList();
        foreach (var part in placed)
            _objects.Put(part);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, placed, [piece.Id]));
        return placed;
    }

    // Null when it was gone already.
    public async Task<PlotRecord?> MoveSignAsync(PlotRecord plot, Vector3 sign, float yaw)
    {
        var moved = await persistence.Writer.EnqueueAsync(MoveSignJob, (db, ct) => PlotBook.MoveSignAsync(db, plot.Id, sign.X, sign.Y, sign.Z, yaw, ct));
        if (!moved || !_plots.TryFind(plot.Id, out var current))
            return null;

        var signed = current with { SignPosition = sign, SignYaw = yaw };
        _plots.Replace(signed);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, plot.AreaId);
        return signed;
    }

    // Out of memory only once it is out of the database, its pieces with it, and its home with that home's pieces (the
    // database takes them along). False when another removal took it first.
    public async Task<bool> RemovePlotAsync(PlotRecord plot)
    {
        var home = _plots.FindHomeOf(plot.Id);
        var removed = await persistence.Writer.EnqueueAsync(RemovePlotJob, (db, ct) => PlotBook.RemovePlotAsync(db, plot.Id, ct));
        if (home is not null)
            Forget(home);
        Forget(plot);
        return removed;
    }

    private void Forget(PlotRecord plot)
    {
        _plots.Remove(plot.Id);
        _objects.RemovePlot(plot.Id);
        _builders.RemovePlot(plot.Id);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, plot.AreaId);
        callbacks.Raise(PlotRemovedEvent, PlotRemoved, plot);
    }

    // The plot's home, in the interior chosen: it has no tiles, sign or price, and its owner and builders are the plot's.
    public async Task<PlotRecord> AddHomeAsync(PlotRecord outside, string interior, AreaId area, float groundZ, string madeByRef)
    {
        var row = new Plot
        {
            Area = area.ToManaged(),
            GroundZ = groundZ,
            Height = Settings.PlotHeight,
            Kind = outside.Kind,
            ForSale = false,
            HomeOf = outside.Id,
            Interior = interior,
            MadeByRef = madeByRef,
            MadeAt = clock.UtcNow,
        };
        var id = await persistence.Writer.EnqueueAsync(AddHomeJob, (db, ct) => PlotBook.AddPlotAsync(db, row, ct));
        var home = ToRecord(row) with { Id = id };
        _plots.Add(home);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, home.AreaId);
        return home;
    }

    // Null when the home is gone, or something stands in it already.
    public async Task<PlotRecord?> SetInteriorAsync(PlotRecord home, string interior, AreaId area, float groundZ)
    {
        if (_objects.CountOn(home.Id) > 0
            || !await persistence.Writer.EnqueueAsync(InteriorJob, (db, ct) => PlotBook.SetInteriorAsync(db, home.Id, interior, area.ToManaged(), groundZ, ct))
            || !_plots.TryFind(home.Id, out var current))
            return null;

        var now = current with { Interior = interior, Area = area.ToManaged(), Box = current.Box with { GroundZ = groundZ } };
        _plots.Replace(now);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, home.AreaId);
        callbacks.Raise(PlotsChangedEvent, PlotsChanged, now.AreaId);
        return now;
    }

    // Rotation: pitch, yaw and roll.
    public async Task<PlotObjectRecord> AddObjectAsync(PlotRecord plot, Piece piece, Vector3 position, Vector3 rotation, PlotObjectState state,
        uint refId, string placedByRef, MaterialBill paid)
    {
        var row = new PlotObject
        {
            PlotId = plot.Id,
            Piece = piece.Key,
            X = position.X,
            Y = position.Y,
            Z = position.Z,
            Pitch = rotation.X,
            Yaw = rotation.Y,
            Roll = rotation.Z,
            State = state,
            RefId = refId == 0 ? null : refId,
            Collides = piece.Collides,
            PlacedByRef = placedByRef,
            PlacedAt = clock.UtcNow,
            Paid = paid.Format(),
        };
        var id = await persistence.Writer.EnqueueAsync(AddObjectJob, (db, ct) => PlotBook.AddObjectAsync(db, row, ct));
        var placed = ToRecord(row) with { Id = id };
        _objects.Put(placed);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, [placed], []));
        return placed;
    }

    // Null when it was gone already.
    public async Task<PlotObjectRecord?> MoveObjectAsync(PlotRecord plot, PlotObjectRecord piece, Vector3 position, Vector3 rotation)
    {
        var row = ToMoveRow(piece.Id, position, rotation);
        var moved = await persistence.Writer.EnqueueAsync(MoveObjectJob, (db, ct) => PlotBook.MoveObjectAsync(db, row, ct));
        if (!moved || !_objects.TryFind(piece.Id, out var current))
            return null;

        var placed = current with { Position = position, Rotation = rotation };
        _objects.Put(placed);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, [placed], []));
        return placed;
    }

    private static PlotObjectMove ToMoveRow(long id, Vector3 position, Vector3 rotation) =>
        new(id, position.X, position.Y, position.Z, rotation.X, rotation.Y, rotation.Z);

    // The game's object of a piece made again under a new ref id. Null when the piece is gone.
    public async Task<PlotObjectRecord?> SetObjectRefAsync(PlotRecord plot, PlotObjectRecord piece, uint refId)
    {
        var set = await persistence.Writer.EnqueueAsync(SetRefJob, (db, ct) => PlotBook.SetObjectRefAsync(db, piece.Id, refId, ct));
        if (!set || !_objects.TryFind(piece.Id, out var current))
            return null;

        var made = current with { RefId = refId };
        _objects.Put(made);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, [made], []));
        return made;
    }

    // False when it was gone already.
    public async Task<bool> RemoveObjectAsync(PlotRecord plot, PlotObjectRecord piece)
    {
        var removed = await persistence.Writer.EnqueueAsync(RemoveObjectJob, (db, ct) => PlotBook.RemoveObjectAsync(db, piece.Id, ct));
        _objects.Remove(piece.Id);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, [], [piece.Id]));
        return removed;
    }

    // Whether the pieces block whoever walks into them. The ones still on the plot, as they now are.
    public async Task<IReadOnlyList<PlotObjectRecord>> SetCollisionAsync(PlotRecord plot, IReadOnlyList<PlotObjectRecord> pieces, bool collides)
    {
        var ids = pieces.Select(p => p.Id).ToList();
        await persistence.Writer.EnqueueAsync(SetCollisionJob, (db, ct) => PlotBook.SetCollisionAsync(db, ids, collides, ct));
        var changed = new List<PlotObjectRecord>(ids.Count);
        foreach (var id in ids)
        {
            if (!_objects.TryFind(id, out var current))
                continue;

            var now = current with { Collides = collides };
            _objects.Put(now);
            changed.Add(now);
        }

        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, changed, []));
        return changed;
    }

    // Every piece moves, or none: null when one of them was gone already. Where each now stands, in the order given.
    public async Task<IReadOnlyList<PlotObjectRecord>?> MoveObjectsAsync(PlotRecord plot, IReadOnlyList<PieceMove> moves)
    {
        var rows = moves.Select(m => ToMoveRow(m.Piece.Id, m.Position, m.Rotation)).ToList();
        if (!await persistence.Writer.EnqueueAsync(MoveObjectsJob, (db, ct) => PlotBook.MoveObjectsAsync(db, rows, ct)))
            return null;

        var placed = new List<PlotObjectRecord>(moves.Count);
        foreach (var move in moves)
        {
            var current = _objects.TryFind(move.Piece.Id, out var found) ? found : move.Piece;
            var moved = current with { Position = move.Position, Rotation = move.Rotation };
            _objects.Put(moved);
            placed.Add(moved);
        }

        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, placed, []));
        return placed;
    }

    // Every piece goes, or none: false when one of them was gone already.
    public async Task<bool> RemoveObjectsAsync(PlotRecord plot, IReadOnlyList<PlotObjectRecord> pieces)
    {
        var ids = pieces.Select(p => p.Id).ToList();
        if (!await persistence.Writer.EnqueueAsync(RemoveObjectsJob, (db, ct) => PlotBook.RemoveObjectsAsync(db, ids, ct)))
            return false;

        foreach (var id in ids)
            _objects.Remove(id);
        callbacks.Raise(PiecesChangedEvent, PiecesChanged, new PiecesChange(plot, [], ids));
        return true;
    }

    private static PlotRecord ToRecord(Plot row) => new(
        row.Id,
        row.Area,
        new PlotBox(row.FirstTileX, row.FirstTileY, row.Width, row.Depth, row.GroundZ, row.Height),
        row.Kind,
        row.Price,
        row.WeeklyTax,
        row.OwnerCharacterId,
        new Vector3(row.SignX, row.SignY, row.SignZ),
        row.SignYaw,
        row.SharedWithFaction,
        row.ForSale,
        row.HomeOf,
        row.Interior);

    private static PlotObjectRecord ToRecord(PlotObject row) =>
        new(row.Id, row.PlotId, row.Piece, new Vector3(row.X, row.Y, row.Z), new Vector3(row.Pitch, row.Yaw, row.Roll), row.State,
            row.RefId is { } refId ? (uint)refId : 0, row.Collides, row.PlacedByRef, MaterialBill.Parse(row.Paid));
}
