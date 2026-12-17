using System.Numerics;
using CyrodiilRP.Common.Building;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Props;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// What architect mode shows in the world: the plot's outline, the piece the mouse carries (its mesh without collision and
// its box, green where it fits and red where not), the piece picked and the plot being marked. The point under the mouse
// comes from the line the game's camera casts through it (ILocalProps.TryTraceScreen). The server checks every change
// again. Update thread only.
[Service]
internal sealed partial class ArchitectWorld(ILocalProps props, ICamera camera, BuildingProps building, ArchitectCamera view, RpcHandlers rpc,
    ILogger logger)
{
    // How far the mouse reaches into the world, in centimetres.
    private const float Reach = 20_000f;

    // How high the outline of a plot being marked is drawn, in centimetres. The form sets the real height.
    private const float MarkHeight = 600f;

    // A plot reaches down without end: its outline is drawn this far under its ground, in centimetres, so it shows below
    // a dip in the land.
    private const float ShownBelow = 5000f;

    // The sign's footing is looked for from this far over the plot's ground, and as far under it.
    private const float SignSearch = 3000f;

    private const float LineThickness = 4f;
    private const float PlotLineThickness = 8f;

    // A plot's sides, shaded so it shows from afar: how much of the green shows, more on the plot being marked, and how
    // thick a side is, in centimetres.
    private const float PlotSideOpacity = 0.4f;
    private const float MarkSideOpacity = 0.8f;
    private const float PlotSideHalf = 1f;

    // The gizmo at the middle of the picked piece: its arrows' length as a share of the view's distance and within
    // limits, and how near the mouse a handle is grabbed, in shares of the screen.
    private const float GizmoShare = 0.12f;
    private const float LeastGizmo = 80f;
    private const float MostGizmo = 600f;
    private const float GizmoReach = 0.02f;
    private const float FreeView = 2000f;

    // The turning gizmo's rings: their radius as a share of the arrows' length, the points each is drawn with, a turn's step
    // in degrees (the finest with the grid off), and how nearly edge on a ring may be seen and still be turned by the mouse.
    private const float RingShare = 0.8f;
    private const int RingPoints = 48;
    private const float TurnStep = 15f;
    private const float FreeTurnStep = 1f;
    private const float LeastFacing = 0.05f;

    // Pieces picked together, up to this many, show their own meshes moving with the gizmo's drag. A larger group shows
    // their outlines, as each mesh moved is a call into the engine a frame.
    private const int MostMovedWhole = 50;

    private const float SignFacing = 180f;

    // The game's own houses are built of forms under this path, whose parts teach how each kit mesh stands upright.
    private const string FormsPath = "/Game/Forms/";

    // A kit's part is keyed so (KitSettings).
    private const string KitPrefix = "kit.";

    private const float DegreesPerRadian = 180f / MathF.PI;

    // How far an arrow moves the picked piece with the grid off, in centimetres.
    private const float FreeNudge = 10f;

    // The most parts a piece is taken apart into (ArchitectRules.MostParts on the server), and a part's numbers: x, y, z,
    // pitch, yaw and roll.
    private const int MostParts = 200;
    private const int NumbersPerPart = 6;

    // A part's scale this near 1 is whole.
    private const float ScaleSlack = 0.01f;

    // How near the server's spot is to the one sent for the two to be one, in centimetres and degrees.
    private const float SameSpot = 1f;
    private const float SameTurn = 0.01f;

    // A box this small on the screen, in shares of it, was a click.
    private const float ClickBox = 0.004f;

    // How far above the mouse's hit a carried piece is let fall from, and how far at most, in centimetres.
    private const float RestLift = 60f;
    private const float RestDrop = 2000f;

    private static readonly int[] Steps = [1, 2, 4, 0];

    private readonly Dictionary<string, CataloguePiece> _catalogue = new(StringComparer.Ordinal);

    private long _plotId;
    private ArchitectTool _tool;
    private bool _marking;
    private ArchitectDrag _drag;
    private string? _carried;
    private long _moving;
    private float _yaw;
    private float _raise;
    // The carried piece's pitch and roll: what stands a kit's mesh upright, or the turn a piece already had.
    private Vector2 _tilt;

    // How each kit mesh stands upright, its pitch and roll, by its asset: as the catalogue's houses stand it. Learned
    // once, when a mesh is first carried.
    private readonly Dictionary<string, Vector2> _upright = new(StringComparer.OrdinalIgnoreCase);
    private bool _uprightLearned;
    private int _stepIndex;
    private long _selected;
    // The other pieces picked with the selected one: they move and turn with it, by its step, round the middle of them all.
    private readonly List<long> _others = [];
    // Where pieces moved together were last sent, until the server stands them there.
    private readonly Dictionary<long, PieceSpot> _groupExpected = [];
    // The pieces on the plot built on, as the server listed them: what a box picks from.
    private IReadOnlyList<long> _plotPieces = [];
    // A box drag: where it began on the screen, and whether it adds to what is picked.
    private Vector2 _boxFrom;
    private bool _adding;
    // Pieces carried together along the gizmo's axis: how far they went, and their boxes where they would go.
    private Vector3 _groupShift;
    private readonly List<LocalPropHandle> _groupGhosts = [];
    // The drag of pieces picked together ended where the server is asked to stand them: they stay shown there meanwhile.
    private bool _groupLanded;
    // The piece picked by a click, carried only once the mouse moves with its button down.
    private PendingMove? _pending;
    // Where the mouse last was over the world, so what it carries follows when the view moves under it.
    private Vector2? _lastPoint;
    private readonly List<LocalPropHandle> _highlighted = [];
    private Vector3? _aimed;
    private Vector3? _spot;
    private GhostFit _fit;
    private Vector3 _markStart;
    private PlotBox? _marked;

    private LocalPropHandle? _ghost;
    private LocalPropHandle? _ghostBox;
    private readonly List<LocalPropHandle> _selectionBoxes = [];
    private readonly List<PlotShape> _plotShape = [];
    private readonly List<PlotShape> _choiceBoxes = [];
    private readonly List<PlotShape> _markShape = [];
    // Whether the picked piece shows the gizmo, where it stands and how long its arrows are. The page draws it.
    private bool _gizmoShown;
    private Vector3 _gizmoOrigin;

    private float GizmoLength => Math.Clamp((view.IsActive ? view.Distance : FreeView) * GizmoShare, LeastGizmo, MostGizmo);

    // An axis drag: the axis, where the piece stood, where the mouse went down, and how far a centimetre along the axis
    // moves on the screen.
    private Vector3 _axis;
    private int _axisIndex;
    private Vector3 _axisFrom;
    // Ctrl held on the gizmo: a copy goes where the drag ends and the piece stays. Shift held: the view goes along, by as
    // much as the piece has gone so far.
    private bool _axisCopies;
    private bool _axisCarriesView;
    private Vector3 _axisCarried;
    private Vector2 _axisMouse;
    private Vector2 _axisScreen;

    // A ring drag: the axis turned round and the point it passes through, where on the ring the mouse began (from that
    // point, a unit long), how far it turned, in degrees, and where the picked piece stood and how it was turned.
    private Vector3 _turnAxis;
    private Vector3 _turnPivot;
    private Vector3 _turnFrom;
    private float _turnDegrees;
    private Vector3 _turnPosition;
    private Vector3 _turnRotation;

    // Where the picked piece was last sent, until the server stands it there: held keys move it on from there.
    private PieceSpot? _expected;
    // What Ctrl+C copied, for Ctrl+V.
    private CopiedPiece? _copied;
    // A piece sent to be placed, picked once the server stands it.
    private PieceSpot? _pickWhenPlaced;
    private string? _pickAsset;
    private long _pickAbove;

    // The plot being marked: the side its front and sign are at, and whether the staff turned it (or it faces the view).
    private PlotEdge _markFront;
    private bool _frontTurned;
    private LocalPropHandle? _signGhost;

    public event Action<GhostFit>? FitChanged;

    public event Action<string>? SelectionChanged;

    // Every piece picked, the selected one first: empty for none.
    public event Action<IReadOnlyList<long>>? GroupChanged;

    // The box a drag over the plot draws, null once it is let go.
    public event Action<ScreenBox?>? BoxChanged;

    public event Action<int, int>? MarkChanged;

    // A turn or a lift of the picked piece that would not fit.
    public event Action<GhostFit>? Refused;

    // Why the picked piece could not be taken apart.
    public event Action<BreakRefusal>? BreakRefused;

    // Steps of the grid a tile: 1, 2 or 4, or 0 for none.
    public int Step => Steps[_stepIndex];

    // A carried piece settles on what is under it, or stands on the plot's ground.
    public bool Settle { get; set; } = true;

    // How far a step up or down goes, in centimetres, as the page's panel picks it: the gizmo's height snaps to it.
    public int HeightStep { get; set; } = 10;

    // Which way the gizmo's arrows and the move keys go.
    public GizmoSpace Space { get; set; } = GizmoSpace.World;

    // Whether the gizmo moves the picked pieces or turns them.
    public GizmoTool Gizmo { get; set; } = GizmoTool.Move;

    public void SetCatalogue(string[] keys, string[] assets, float[] scales)
    {
        if (assets.Length != keys.Length || scales.Length != keys.Length)
        {
            logger.LogError("[CyrodiilRP] The server sent {Keys} keys, {Assets} assets and {Scales} scales for the building catalogue.",
                keys.Length, assets.Length, scales.Length);
            return;
        }

        for (var index = 0; index < keys.Length; index++)
        {
            var old = _catalogue.GetValueOrDefault(keys[index]);
            _catalogue[keys[index]] = new CataloguePiece(keys[index], assets[index], scales[index],
                old is not null && old.Asset == assets[index] && old.Scale == scales[index] ? old.Bounds : null);
        }
    }

    // On the plot, or (0) choosing one or marking a new one.
    public void Begin(long plotId, ArchitectTool tool)
    {
        Cancel();
        Deselect();
        ClearMark();
        _plotId = plotId;
        _tool = tool;
        _marking = tool == ArchitectTool.Mark;
        building.BuildOn(tool == ArchitectTool.Build ? plotId : 0);
        DrawPlot();
    }

    public void End()
    {
        Cancel();
        Deselect();
        ClearMark();
        RemoveShapes(_plotShape);
        RemoveChoices();
        _plotId = 0;
        _tool = ArchitectTool.Choose;
        _marking = false;
        building.BuildOn(0);
    }

    // Again after the server's plots came, so a plot whose size changed is drawn as it is. Choosing, every plot around.
    public void DrawPlot()
    {
        RemoveShapes(_plotShape);
        RemoveChoices();
        switch (_tool)
        {
            case ArchitectTool.Choose:
                foreach (var id in building.PlotIds)
                {
                    if (building.TryFindPlot(id, out var each))
                        DrawPlotShape(each, _choiceBoxes, PlotSideOpacity);
                }

                return;
            case ArchitectTool.Mark:
                return;
            case ArchitectTool.Build:
                if (!building.IsHome(_plotId) && building.TryFindPlot(_plotId, out var box))
                    DrawPlotShape(box, _plotShape, PlotSideOpacity);
                // The plot's sign is picked and moved as a piece of its own (BuildingProps.SignIdOf)
                if (building.SignAsset is { } signAsset && !_catalogue.ContainsKey(PlotSigns.Key))
                    _catalogue[PlotSigns.Key] = new CataloguePiece(PlotSigns.Key, signAsset, 1f, null);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(_tool), _tool, "Not an architect tool.");
        }
    }

    private void RemoveChoices() => RemoveShapes(_choiceBoxes);

    private void RemoveAll(List<LocalPropHandle> handles)
    {
        foreach (var handle in handles)
            props.Remove(handle);
        handles.Clear();
    }

    // A plot's green outline and its sides shaded green, so a plot is found at a glance.
    private void DrawPlotShape(PlotBox box, List<PlotShape> into, float opacity)
    {
        var shape = new PlotShape(box, props.PlaceBox(PlotOutline(box)), [], NoSides, opacity);
        into.Add(ShadeSides(shape));
    }

    private void RemoveShapes(List<PlotShape> shapes)
    {
        foreach (var shape in shapes)
        {
            props.Remove(shape.Outline);
            foreach (var side in shape.Sides)
                props.Remove(side);
        }

        shapes.Clear();
    }

    // Only the sides across the plot from the view are shaded, as if each showed only its inner face: the near ones would
    // hide what is built behind them. From over the plot every side is across it.
    private PlotShape ShadeSides(PlotShape shape)
    {
        var shown = view.IsActive ? SidesSeenFrom(shape.Box, view.Position) : AllSides;
        if (shown == shape.Shown)
            return shape;

        foreach (var side in shape.Sides)
            props.Remove(side);

        var outline = PlotOutline(shape.Box);
        var center = outline.Center;
        var half = outline.HalfSize;
        var sides = new List<LocalPropHandle>();
        if ((shown & LowXSide) != 0)
            sides.Add(Side(center with { X = shape.Box.MinX }, half with { X = PlotSideHalf }));
        if ((shown & HighXSide) != 0)
            sides.Add(Side(center with { X = shape.Box.MaxX }, half with { X = PlotSideHalf }));
        if ((shown & LowYSide) != 0)
            sides.Add(Side(center with { Y = shape.Box.MinY }, half with { Y = PlotSideHalf }));
        if ((shown & HighYSide) != 0)
            sides.Add(Side(center with { Y = shape.Box.MaxY }, half with { Y = PlotSideHalf }));
        return shape with { Sides = sides, Shown = shown };

        LocalPropHandle Side(Vector3 at, Vector3 size) =>
            props.PlaceFill(new BoxFill(at, size, 0f, Colour.Plot.Red, Colour.Plot.Green, Colour.Plot.Blue, shape.Opacity));
    }

    // A side is across the plot when the view stands on the plot's side of it.
    private static int SidesSeenFrom(PlotBox box, Vector3 from) =>
        (from.X > box.MinX ? LowXSide : NoSides) | (from.X < box.MaxX ? HighXSide : NoSides)
        | (from.Y > box.MinY ? LowYSide : NoSides) | (from.Y < box.MaxY ? HighYSide : NoSides);

    private void ShadeAll(List<PlotShape> shapes)
    {
        for (var index = 0; index < shapes.Count; index++)
            shapes[index] = ShadeSides(shapes[index]);
    }

    // A plot's sides, as bits of which are shaded.
    private const int NoSides = 0;
    private const int LowXSide = 1;
    private const int HighXSide = 2;
    private const int LowYSide = 4;
    private const int HighYSide = 8;
    private const int AllSides = LowXSide | HighXSide | LowYSide | HighYSide;

    // A plot as drawn: its outline, the side fills shown, which sides those are, and how much of their green shows.
    private sealed record PlotShape(PlotBox Box, LocalPropHandle Outline, IReadOnlyList<LocalPropHandle> Sides, int Shown, float Opacity);

    // The mouse went down: on a drawer's piece (its key), or on the world (empty). Adding (Ctrl or Shift held): a piece
    // clicked joins what is picked, or leaves it, and a box adds what it holds.
    // Control and shift: the keys held. Either adds to what is picked; on the gizmo Ctrl copies, Shift carries the view.
    public void Grab(float x, float y, string piece, bool control, bool shift)
    {
        var adding = control || shift;
        Cancel();
        if (piece.Length > 0)
        {
            if (_tool != ArchitectTool.Build || !_catalogue.TryGetValue(piece, out var carried))
            {
                logger.LogWarning("[CyrodiilRP] The architect page carried '{Piece}', which the catalogue does not list here.", piece);
                return;
            }

            Measure(carried);
            _drag = ArchitectDrag.NewPiece;
            _carried = piece;
            _yaw = 0f;
            _tilt = IsKitPart(carried.Key) ? UprightOf(carried.Asset) : Vector2.Zero;
            _raise = 0f;
            Point(x, y);
            return;
        }

        // The gizmo's handles are drawn over everything, so they are grabbed before the world is looked at.
        if (_tool != ArchitectTool.Choose && TryPickRing(x, y, out var ring))
        {
            StartRingDrag(ring, x, y, control);
            return;
        }

        if (_tool != ArchitectTool.Choose && TryPickAxis(x, y, out var axis))
        {
            StartAxisDrag(axis, x, y, control, shift);
            return;
        }

        var traced = props.TryTraceScreen(x, y, Reach, out var trace) && trace.Hit != ScreenHit.Nothing;
        if (_tool == ArchitectTool.Choose)
        {
            if (traced)
                ChoosePlotAt(trace.Location);
            return;
        }

        if (_marking)
        {
            if (!traced)
                return;

            _drag = ArchitectDrag.MarkPlot;
            _markStart = trace.Location;
            ClearMark();
            Point(x, y);
            return;
        }

        var picked = traced ? PieceHit(trace) : 0;
        if (picked != 0 && adding)
        {
            TogglePicked(picked);
            return;
        }

        if (picked != 0 && building.TryFindPiece(picked, out var prop) && FindKey(prop.Asset) is { } key)
        {
            SetPicked([picked]);
            _pending = new PendingMove(picked, key, prop.Rotation.Y, new Vector2(prop.Rotation.X, prop.Rotation.Z));
            return;
        }

        StartBox(x, y, adding);
    }

    private long PieceHit(ScreenTrace trace) => trace.Hit switch
    {
        ScreenHit.LocalProp => building.TryFindPiece(trace.Prop, out var mesh) ? mesh : 0,
        ScreenHit.Reference => building.TryFindByReference(trace.RefId, out var reference) ? reference : 0,
        ScreenHit.World or ScreenHit.Nothing => 0,
        _ => throw new ArgumentOutOfRangeException(nameof(trace), trace.Hit, "Not a screen hit."),
    };

    // Over the ground, or over nothing: a box, which a click without moving leaves as a click.
    private void StartBox(float x, float y, bool adding)
    {
        _drag = ArchitectDrag.BoxSelect;
        _boxFrom = new Vector2(x, y);
        _adding = adding;
        BoxChanged?.Invoke(new ScreenBox(_boxFrom, _boxFrom));
    }

    // The plot's pieces whose middle the box holds on the screen. A click on the ground lets go of what is picked.
    private void FinishBox(ScreenBox box)
    {
        _drag = ArchitectDrag.None;
        BoxChanged?.Invoke(null);
        if (MathF.Abs(box.To.X - box.From.X) < ClickBox && MathF.Abs(box.To.Y - box.From.Y) < ClickBox)
        {
            if (!_adding)
                Deselect();
            return;
        }

        var held = _plotPieces.Where(id => building.TryFindPiece(id, out var prop) && camera.TryProject(MiddleOf(prop), out var at) && box.Holds(at));
        SetPicked(_adding ? [.. Picked, .. held] : held.ToList());
    }

    // The pieces of the plot built on, by the server's list of them.
    public void SetPlotPieces(long[] pieces) => _plotPieces = pieces;

    // The page's list picked these: they become what is picked, the last the selected one.
    public void PickPieces(IReadOnlyList<long> pieces)
    {
        Cancel();
        if (_tool != ArchitectTool.Build)
            return;

        SetPicked(pieces);
    }

    // The picked pieces block whoever walks into them, or not: the server changes the meshes among them.
    public void SetCollision(bool collides)
    {
        if (_selected != 0)
            rpc.SendArchitectSetCollision([.. Picked], collides);
    }

    // Where a piece of the plot stands, for the view to look at it.
    public bool TryFindMiddle(long id, out Vector3 middle)
    {
        middle = default;
        if (!building.TryFindPiece(id, out var prop))
            return false;

        middle = MiddleOf(prop);
        return true;
    }

    // The piece at the point (the crosshair, in the player's own view) picked, as a click picks it, nothing carried.
    public void PickAt(float x, float y)
    {
        Cancel();
        if (_tool != ArchitectTool.Build || !props.TryTraceScreen(x, y, Reach, out var trace))
            return;

        var picked = PieceHit(trace);
        if (picked != 0)
            SetPicked([picked]);
    }

    // A click on a plot's ground opens it to build on.
    private void ChoosePlotAt(Vector3 point)
    {
        foreach (var id in building.PlotIds)
        {
            if (building.TryFindPlot(id, out var box) && box.Contains(point.X, point.Y))
            {
                rpc.SendArchitectChoose(id);
                return;
            }
        }
    }

    // The picked piece is carried from where it stands once the mouse moved with its button down.
    private void StartCarrying(PendingMove pending)
    {
        _pending = null;
        ClearSelectionDrawing();
        _drag = ArchitectDrag.MovePiece;
        _carried = pending.Key;
        _moving = pending.Id;
        _yaw = pending.Yaw;
        _tilt = pending.Tilt;
        _raise = 0f;
        building.Hide(pending.Id);
    }

    public void Point(float x, float y)
    {
        if (_drag == ArchitectDrag.None && _pending is { } pending)
            StartCarrying(pending);

        _lastPoint = new Vector2(x, y);

        switch (_drag)
        {
            case ArchitectDrag.None:
                return;
            case ArchitectDrag.NewPiece:
            case ArchitectDrag.MovePiece:
                AimPiece(x, y);
                return;
            case ArchitectDrag.MarkPlot:
                AimMark(x, y);
                return;
            case ArchitectDrag.AxisMove:
                AimAxis(x, y);
                return;
            case ArchitectDrag.AxisTurn:
                AimRing(x, y);
                return;
            case ArchitectDrag.BoxSelect:
                BoxChanged?.Invoke(new ScreenBox(_boxFrom, new Vector2(x, y)));
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(_drag), _drag, "Not an architect drag.");
        }
    }

    // The gizmo's handle under the mouse, if any, by its axis's index (x, y, z): the arrow whose line on the screen passes
    // nearest.
    private bool TryPickAxis(float x, float y, out int axis)
    {
        axis = NoAxis;
        if (!_gizmoShown || Gizmo != GizmoTool.Move)
            return false;

        var mouse = new Vector2(x, y);
        var nearest = GizmoReach;
        var axes = GizmoAxes();
        for (var index = 0; index < axes.Length; index++)
        {
            if (!camera.TryProject(_gizmoOrigin, out var from) || !camera.TryProject(_gizmoOrigin + axes[index] * GizmoLength, out var to))
                continue;

            var distance = DistanceToSegment(mouse, from, to);
            if (distance > nearest)
                continue;

            nearest = distance;
            axis = index;
        }

        return axis != NoAxis;
    }

    private const int NoAxis = -1;

    // The gizmo's x, y and z: the world's, or the picked piece's own turned by its yaw, z up either way.
    private Vector3[] GizmoAxes()
    {
        if (Space == GizmoSpace.World || !TryFindSelected(out var prop))
            return Axes;

        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, prop.Rotation.Y * MathF.PI / 180f);
        return [Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn), Vector3.UnitZ];
    }

    // The rings round the world's axes, or round the picked piece's own as it is turned. A game object (furniture, a
    // container, a door) stands upright, so with one picked only the ring round up shows, and up is the world's.
    private Vector3[] RingAxes()
    {
        if (Space == GizmoSpace.World || !TryFindSelected(out var prop) || PicksGameObject)
            return Axes;

        var turn = UnrealRotator.ToQuaternion(prop.Rotation);
        return [Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn), Vector3.Transform(Vector3.UnitZ, turn)];
    }

    private bool PicksGameObject => Picked.Any(building.IsGameObject);

    private int[] RingIndexes => PicksGameObject ? [UpAxis] : [0, 1, UpAxis];

    private const int UpAxis = 2;

    // A ring on the screen, or empty when a point of it is behind the view. The game projects four points of its flat,
    // one projection costing a call into the engine, and the rest of the ring follows from them.
    private Vector2[] ProjectRing(Vector3[] axes, int index)
    {
        var radius = GizmoLength * RingShare;
        var along = axes[(index + 1) % Axes.Length] * radius;
        var across = axes[(index + 2) % Axes.Length] * radius;
        if (!camera.TryProject(_gizmoOrigin + along, out var east) || !camera.TryProject(_gizmoOrigin - along, out var west)
            || !camera.TryProject(_gizmoOrigin + across, out var north) || !camera.TryProject(_gizmoOrigin - across, out var south)
            || !PlaneProjection.TryFit(east, west, north, south, out var plane))
            return [];

        var points = new Vector2[RingPoints];
        for (var point = 0; point < RingPoints; point++)
        {
            var angle = point * 2f * MathF.PI / RingPoints;
            if (!plane.TryMap(MathF.Cos(angle), MathF.Sin(angle), out points[point]))
                return [];
        }

        return points;
    }

    // The ring under the mouse, if any, by its axis's index: the one whose line on the screen passes nearest.
    private bool TryPickRing(float x, float y, out int ring)
    {
        ring = NoAxis;
        if (!_gizmoShown || Gizmo != GizmoTool.Turn)
            return false;

        var mouse = new Vector2(x, y);
        var nearest = GizmoReach;
        var axes = RingAxes();
        foreach (var index in RingIndexes)
        {
            var points = ProjectRing(axes, index);
            for (var point = 0; point < points.Length; point++)
            {
                var distance = DistanceToSegment(mouse, points[point], points[(point + 1) % points.Length]);
                if (distance > nearest)
                    continue;

                nearest = distance;
                ring = index;
            }
        }

        return ring != NoAxis;
    }

    // Where the mouse's line meets the turning ring's flat, as a way out from the gizmo's middle a unit long. Null when the
    // ring is seen nearly edge on, where the meeting point leaps with every pixel.
    private Vector3? OnRingPlane(float x, float y)
    {
        if (!props.TryTraceScreen(x, y, Reach, out var trace))
            return null;

        var facing = Vector3.Dot(trace.Direction, _turnAxis);
        if (MathF.Abs(facing) < LeastFacing)
            return null;

        var along = Vector3.Dot(_turnPivot - trace.Origin, _turnAxis) / facing;
        var from = trace.Origin + trace.Direction * along - _turnPivot;
        return from.LengthSquared() > float.Epsilon ? Vector3.Normalize(from) : null;
    }

    // The picked piece, or pieces, turned round one axis through the gizmo's middle. Ctrl leaves the pieces where they are
    // and a turned copy where the drag ends.
    private void StartRingDrag(int index, float x, float y, bool copies)
    {
        if (!TryFindSelected(out var prop) || FindKey(prop.Asset) is not { } key)
            return;

        _turnAxis = RingAxes()[index];
        _turnPivot = _gizmoOrigin;
        if (OnRingPlane(x, y) is not { } from)
            return;

        _pending = null;
        ClearSelectionDrawing();
        _drag = ArchitectDrag.AxisTurn;
        _turnFrom = from;
        _turnDegrees = 0f;
        _axisCopies = copies;
        _axisCarriesView = false;
        if (IsGroup)
        {
            _moving = 0;
            _carried = null;
            ShowGroupGhosts();
            return;
        }

        _carried = key;
        _moving = _selected;
        _turnPosition = prop.Position;
        _turnRotation = prop.Rotation;
        _yaw = prop.Rotation.Y;
        _tilt = new Vector2(prop.Rotation.X, prop.Rotation.Z);
        _raise = 0f;
        if (!copies)
            building.Hide(_moving);
        ShowGhost(prop.Position);
    }

    // As far round as the mouse went round the gizmo's middle, on the ring's flat, by whole steps.
    private void AimRing(float x, float y)
    {
        if (OnRingPlane(x, y) is not { } to)
            return;

        var degrees = MathF.Atan2(Vector3.Dot(Vector3.Cross(_turnFrom, to), _turnAxis), Vector3.Dot(_turnFrom, to)) * DegreesPerRadian;
        var step = Step > 0 ? TurnStep : FreeTurnStep;
        _turnDegrees = MathF.Round(degrees / step) * step;
        if (IsGroup)
        {
            ShowGroupGhosts();
            return;
        }

        var turned = TurnedSpot(_turnPosition, _turnRotation);
        _yaw = turned.Rotation.Y;
        _tilt = new Vector2(turned.Rotation.X, turned.Rotation.Z);
        ShowGhost(turned.Position);
    }

    // A piece's spot turned round the ring's axis through the gizmo's middle, by as much as the drag turned.
    private PieceSpot TurnedSpot(Vector3 position, Vector3 rotation)
    {
        var turn = Quaternion.CreateFromAxisAngle(_turnAxis, _turnDegrees / DegreesPerRadian);
        return new PieceSpot(_turnPivot + Vector3.Transform(position - _turnPivot, turn), UnrealRotator.FromQuaternion(turn * UnrealRotator.ToQuaternion(rotation)));
    }

    // How far one step along the piece's own axis goes, in centimetres, 0 for none: the grid's step, the height step up,
    // or the piece's own length on that axis.
    private float PieceStep(Prop prop, int axis)
    {
        if (Space == GizmoSpace.PieceSize && KeyOf(prop) is { } key && _catalogue[key].Bounds is { } bounds)
        {
            return axis switch
            {
                0 => bounds.Size.X,
                1 => bounds.Size.Y,
                2 => bounds.Size.Z,
                _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Not an axis of the gizmo."),
            };
        }

        if (axis == 2)
            return HeightStep;

        return Step > 0 ? BuildingGrid.TileCentimetres / Step : 0f;
    }

    private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
    {
        var along = to - from;
        var share = along.LengthSquared() > 0f ? Math.Clamp(Vector2.Dot(point - from, along) / along.LengthSquared(), 0f, 1f) : 0f;
        return Vector2.Distance(point, from + along * share);
    }

    // The picked piece carried along one axis: the rest of it stays where it stood. Pieces picked together go along it
    // together, shown by their boxes.
    private void StartAxisDrag(int index, float x, float y, bool copies, bool carriesView)
    {
        var axis = GizmoAxes()[index];
        if (!TryFindSelected(out var prop) || FindKey(prop.Asset) is not { } key
            || !camera.TryProject(_gizmoOrigin, out var from) || !camera.TryProject(_gizmoOrigin + axis * GizmoLength, out var to))
            return;

        var screen = (to - from) / GizmoLength;
        if (screen.LengthSquared() <= float.Epsilon)
            return;

        _pending = null;
        ClearSelectionDrawing();
        _drag = ArchitectDrag.AxisMove;
        _axis = axis;
        _axisIndex = index;
        _axisFrom = prop.Position;
        _axisMouse = new Vector2(x, y);
        _axisScreen = screen;
        _axisCopies = copies;
        _axisCarriesView = carriesView;
        _axisCarried = Vector3.Zero;
        if (IsGroup)
        {
            _moving = 0;
            _carried = null;
            _groupShift = Vector3.Zero;
            ShowGroupGhosts();
            return;
        }

        _carried = key;
        _moving = _selected;
        _yaw = prop.Rotation.Y;
        _tilt = new Vector2(prop.Rotation.X, prop.Rotation.Z);
        _raise = 0f;
        // A copy leaves the piece standing where it is
        if (!copies)
            building.Hide(_moving);
        ShowGhost(prop.Position);
    }

    // Along the axis as far as the mouse went along its line on the screen, snapped as the grid or the height step say.
    private void AimAxis(float x, float y)
    {
        var moved = new Vector2(x, y) - _axisMouse;
        var centimetres = Vector2.Dot(moved, _axisScreen) / _axisScreen.LengthSquared();
        var at = _axisFrom + _axis * centimetres;
        if (Space != GizmoSpace.World && TryFindSelected(out var prop))
        {
            // By whole steps from where it stood, along its own axis
            var step = PieceStep(prop, _axisIndex);
            if (step > 0f)
                at = _axisFrom + _axis * (MathF.Round(centimetres / step) * step);
        }
        else
        {
            if (_axis.X != 0f && Step > 0)
                at.X = BuildingGrid.Snap(at.X, Step);
            if (_axis.Y != 0f && Step > 0)
                at.Y = BuildingGrid.Snap(at.Y, Step);
            if (_axis.Z != 0f && HeightStep > 0)
            {
                var ground = building.TryFindPlot(_plotId, out var plot) ? plot.GroundZ : 0f;
                at.Z = ground + MathF.Round((at.Z - ground) / HeightStep) * HeightStep;
            }
        }

        // Noted before the view moves: moving it aims the drag again (view.Moved), which finds it carried already
        if (_axisCarriesView)
        {
            var by = at - _axisFrom - _axisCarried;
            _axisCarried = at - _axisFrom;
            view.Carry(by);
        }

        if (IsGroup)
        {
            _groupShift = at - _axisFrom;
            ShowGroupGhosts();
            return;
        }

        ShowGhost(at);
    }

    // The boxes of the pieces carried together, where they would go, green where every one fits and red where one does not.
    // A group of a few shows its own meshes moving, a larger one its outlines, and the game's objects (furniture, a
    // container, a door) always their outlines. The outlines placed at the drag's start are moved after.
    private void ShowGroupGhosts()
    {
        var worst = GhostFit.Fits;
        var picked = Picked;
        var whole = picked.Count <= MostMovedWhole;
        var outlines = 0;
        foreach (var id in picked)
        {
            if (!TryFindPicked(id, out var prop) || KeyOf(prop) is not { } key)
                continue;

            var spot = GroupSpotOf(prop);
            var fit = Judge(_catalogue[key], spot.Position, spot.Rotation.Y);
            if (fit != GhostFit.Fits)
                worst = fit;
            if (whole && !building.IsGameObject(id))
            {
                building.ShowAt(id, spot.Position, spot.Rotation);
                continue;
            }

            if (_catalogue[key].Bounds is not { } bounds)
                continue;

            var outline = PieceOutline(bounds, spot.Position, spot.Rotation.Y, Colour.Picked);
            if (outlines < _groupGhosts.Count)
                props.Move(_groupGhosts[outlines], outline.Center, new Vector3(0f, outline.Yaw, 0f));
            else
                _groupGhosts.Add(props.PlaceBox(outline));
            outlines++;
        }

        _spot = _drag == ArchitectDrag.AxisTurn ? _turnPivot : _axisFrom + _groupShift;
        SetFit(worst);
    }

    // Where a piece of the group goes as the gizmo's drag has carried or turned it so far.
    private PieceSpot GroupSpotOf(Prop prop) => _drag == ArchitectDrag.AxisTurn
        ? TurnedSpot(prop.Position, prop.Rotation)
        : new PieceSpot(prop.Position + _groupShift, prop.Rotation);

    // Where every picked piece goes as the drag has carried or turned them, null when one is gone.
    private Dictionary<long, PieceSpot>? GroupSpots()
    {
        var spots = new Dictionary<long, PieceSpot>();
        foreach (var id in Picked)
        {
            if (!TryFindPicked(id, out var prop))
                return null;

            spots[id] = GroupSpotOf(prop);
        }

        return spots;
    }

    // Where the gizmo shows on the screen now: its middle and the tip of each arrow, a tip behind the view null.
    public bool TryProjectGizmo(out GizmoOnScreen gizmo)
    {
        gizmo = default;
        if (!_gizmoShown || !camera.TryProject(_gizmoOrigin, out var origin))
            return false;

        if (Gizmo == GizmoTool.Turn)
        {
            var ringAxes = RingAxes();
            var shown = RingIndexes;
            Vector2[][] rings = [.. Enumerable.Range(0, Axes.Length).Select(index => shown.Contains(index) ? ProjectRing(ringAxes, index) : Array.Empty<Vector2>())];
            gizmo = new GizmoOnScreen(origin, null, null, null, rings);
            return true;
        }

        var axes = GizmoAxes();
        gizmo = new GizmoOnScreen(origin, ProjectTip(axes[0]), ProjectTip(axes[1]), ProjectTip(axes[2]), []);
        return true;
    }

    private Vector2? ProjectTip(Vector3 axis) => camera.TryProject(_gizmoOrigin + axis * GizmoLength, out var tip) ? tip : null;

    private static readonly Vector3[] Axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];

    // The mouse went up over the world: what it carried goes there, if it fits.
    public void Drop(float x, float y)
    {
        // A click on a piece picks it and leaves it where it stands
        if (_drag == ArchitectDrag.None)
        {
            _pending = null;
            return;
        }

        Point(x, y);
        switch (_drag)
        {
            case ArchitectDrag.None:
                return;
            case ArchitectDrag.NewPiece:
                if (_fit == GhostFit.Fits && _spot is { } spot && _carried is { } piece)
                    Place(piece, spot, CarriedRotation);
                Cancel();
                return;
            case ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn when IsGroup:
                var spots = GroupSpots();
                var fits = _fit == GhostFit.Fits;
                var copiesGroup = _axisCopies;
                _groupLanded = fits && spots is not null && !copiesGroup;
                Cancel();
                if (fits && spots is not null && copiesGroup)
                    CopyGroup(spots);
                else if (spots is not null && _groupLanded && !SendGroup(spots))
                    ShowPickedWhereTheyStand();
                _groupLanded = false;
                return;
            case ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn when _axisCopies:
                if (_fit == GhostFit.Fits && _spot is { } copied && _carried is { } original)
                    Place(original, copied, CarriedRotation);
                Cancel();
                return;
            case ArchitectDrag.MovePiece:
            case ArchitectDrag.AxisMove:
            case ArchitectDrag.AxisTurn:
                if (_fit == GhostFit.Fits && _spot is { } moved)
                    rpc.SendArchitectMove(_moving, MoveNumbers(new PieceSpot(moved, CarriedRotation)));
                Cancel();
                return;
            case ArchitectDrag.MarkPlot:
                _drag = ArchitectDrag.None;
                return;
            case ArchitectDrag.BoxSelect:
                FinishBox(new ScreenBox(_boxFrom, new Vector2(x, y)));
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(_drag), _drag, "Not an architect drag.");
        }
    }

    // What the mouse carried goes back where it was, a piece out of the drawer back into it.
    public void Cancel()
    {
        if (_drag is ArchitectDrag.MovePiece or ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn && _moving != 0)
            building.Show(_moving);
        if (_drag is ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn && IsGroup && !_groupLanded)
            ShowPickedWhereTheyStand();
        if (_drag == ArchitectDrag.BoxSelect)
            BoxChanged?.Invoke(null);

        RemoveAll(_groupGhosts);
        _groupShift = Vector3.Zero;
        _axisCopies = false;
        _axisCarriesView = false;
        _drag = ArchitectDrag.None;
        _pending = null;
        _lastPoint = null;
        _carried = null;
        _moving = 0;
        _spot = null;
        Remove(ref _ghost);
        _aimed = null;
        Remove(ref _ghostBox);
        SetFit(GhostFit.None);
        if (_selected != 0)
            DrawSelection();
    }

    // The carried piece, or else the picked one, which is moved at once if it still fits.
    public void Turn(float degrees)
    {
        if (_drag is ArchitectDrag.NewPiece or ArchitectDrag.MovePiece)
        {
            _yaw = BuildingGrid.StepToward(_yaw, 0f, degrees);
            Redraw();
            return;
        }

        if (!TryFindSelected(out var prop))
            return;

        var yaw = BuildingGrid.StepToward(prop.Rotation.Y, 0f, degrees);
        if (IsGroup)
            MoveGroup(Vector3.Zero, yaw - prop.Rotation.Y);
        else
            MoveSelected(prop, prop.Position, prop.Rotation with { Y = yaw });
    }

    // Up or down to the next step of the size asked: from where the piece rests while it is carried, from the plot's
    // ground once it stands, so pieces raised alike stand level.
    public void Raise(float centimetres)
    {
        if (_drag is ArchitectDrag.NewPiece or ArchitectDrag.MovePiece)
        {
            _raise = BuildingGrid.StepToward(_raise, 0f, centimetres);
            Redraw();
            return;
        }

        if (!TryFindSelected(out var prop))
            return;

        var ground = building.TryFindPlot(_plotId, out var plot) ? plot.GroundZ : 0f;
        var z = BuildingGrid.StepToward(prop.Position.Z, ground, centimetres);
        if (IsGroup)
            MoveGroup(new Vector3(0f, 0f, z - prop.Position.Z), 0f);
        else
            MoveSelected(prop, prop.Position with { Z = z }, prop.Rotation);
    }

    public int NextStep()
    {
        _stepIndex = (_stepIndex + 1) % Steps.Length;
        return Step;
    }

    // One of 1, 2, 4 or 0, as the page's panel picks it. Another number leaves the grid as it is.
    public int SetStep(int steps)
    {
        var index = Array.IndexOf(Steps, steps);
        if (index < 0)
            logger.LogWarning("[CyrodiilRP] The architect page asked for {Steps} steps a tile, which is no grid.", steps);
        else
            _stepIndex = index;
        return Step;
    }

    public void RemoveSelected()
    {
        if (_selected == 0)
            return;

        if (IsGroup)
            rpc.SendArchitectRemoveMany([.. Picked]);
        else
            rpc.SendArchitectRemove(_selected);
        Deselect();
    }

    // The picked piece to the next grid line along the ground: forward is the axis of the grid nearest to where the camera
    // looks, so the arrows move it as they read on screen.
    public void Nudge(int forward, int right)
    {
        if (_drag != ArchitectDrag.None || !TryFindSelected(out var prop))
            return;

        if (Space != GizmoSpace.World)
        {
            NudgeAlongPiece(prop, forward, right);
            return;
        }

        if (!TryFindGridAxes(out var ahead, out var aside))
            return;

        var length = Step > 0 ? BuildingGrid.TileCentimetres / Step : FreeNudge;
        var by = (ahead * forward + aside * right) * length;
        var to = new Vector3(BuildingGrid.StepToward(prop.Position.X, 0f, by.X), BuildingGrid.StepToward(prop.Position.Y, 0f, by.Y), prop.Position.Z);
        if (IsGroup)
            MoveGroup(to - prop.Position, 0f);
        else
            MoveSelected(prop, to, prop.Rotation);
    }

    // A step along the piece's own axis nearest to where the camera looks, or the one to its right: from where it stands,
    // by the grid's step or its own length (10 cm with the grid off).
    private void NudgeAlongPiece(Prop prop, int forward, int right)
    {
        if (!TryFindLooking(out var looking))
            return;

        var axes = GizmoAxes();
        var aheadIndex = MathF.Abs(Vector3.Dot(looking, axes[0])) >= MathF.Abs(Vector3.Dot(looking, axes[1])) ? 0 : 1;
        var asideIndex = 1 - aheadIndex;
        var ahead = axes[aheadIndex] * MathF.Sign(Vector3.Dot(looking, axes[aheadIndex]));
        // Unreal's yaw turns from +X towards +Y, so the right hand of a way along the ground is it turned a quarter that way
        var aside = new Vector3(-ahead.Y, ahead.X, 0f);
        var by = ahead * (forward * StepOrFree(prop, aheadIndex)) + aside * (right * StepOrFree(prop, asideIndex));
        if (IsGroup)
            MoveGroup(by, 0f);
        else
            MoveSelected(prop, prop.Position + by, prop.Rotation);
    }

    private float StepOrFree(Prop prop, int axis) => PieceStep(prop, axis) is > 0f and var step ? step : FreeNudge;

    private bool TryFindLooking(out Vector3 looking)
    {
        looking = view.Ahead;
        if (view.IsActive)
            return true;

        if (!props.TryTraceScreen(0.5f, 0.5f, Reach, out var trace))
            return false;

        looking = trace.Direction with { Z = 0f };
        return true;
    }

    // The grid's axis nearest to where the camera looks, and the one to its right.
    private bool TryFindGridAxes(out Vector2 ahead, out Vector2 aside)
    {
        ahead = default;
        aside = default;
        var looking = view.Ahead;
        if (!view.IsActive)
        {
            if (!props.TryTraceScreen(0.5f, 0.5f, Reach, out var trace))
                return false;

            looking = trace.Direction;
        }

        ahead = MathF.Abs(looking.X) >= MathF.Abs(looking.Y)
            ? new Vector2(MathF.Sign(looking.X), 0f)
            : new Vector2(0f, MathF.Sign(looking.Y));
        // Unreal's yaw turns from +X towards +Y, so the right hand of +X is +Y
        aside = new Vector2(-ahead.Y, ahead.X);
        return true;
    }

    // The picked piece's key and turn, for Paste.
    public bool Copy()
    {
        if (IsGroup || !TryFindSelected(out var prop) || FindKey(prop.Asset) is not { } key)
            return false;

        _copied = new CopiedPiece(key, prop.Rotation);
        return true;
    }

    // What Copy took, put down under the mouse as a piece out of the drawer is, if it fits there.
    public void Paste(float x, float y)
    {
        if (_tool != ArchitectTool.Build || _copied is not { } copied || !_catalogue.TryGetValue(copied.Key, out var piece))
            return;

        Cancel();
        Measure(piece);
        _drag = ArchitectDrag.NewPiece;
        _carried = copied.Key;
        _yaw = copied.Rotation.Y;
        _tilt = new Vector2(copied.Rotation.X, copied.Rotation.Z);
        _raise = 0f;
        Point(x, y);
        if (_fit == GhostFit.Fits && _spot is { } spot)
            Place(copied.Key, spot, CarriedRotation);
        else
            Refused?.Invoke(_fit == GhostFit.None ? GhostFit.NoGround : _fit);

        Cancel();
    }

    // A copy of the picked piece where it stands, picked once it stands, to be moved off it with the keys: in place it
    // fits wherever the piece does.
    public void Duplicate()
    {
        if (_drag != ArchitectDrag.None || IsGroup || !TryFindSelected(out var prop) || FindKey(prop.Asset) is not { } key)
            return;

        Place(key, prop.Position, prop.Rotation);
    }

    // The picked piece let fall onto what is under it, or onto the plot's ground, as a carried piece settles. The game's
    // own furniture stands in its own way, so it cannot be let fall.
    public void SnapToFloor()
    {
        if (_drag != ArchitectDrag.None || IsGroup || !TryFindSelected(out var prop) || FindKey(prop.Asset) is not { } key
            || !_catalogue.TryGetValue(key, out var piece))
            return;

        Measure(piece);
        piece = _catalogue[key];
        var bottom = piece.Bounds is { } bounds ? bounds.Min.Z : 0f;
        float? z;
        if (!Settle && building.TryFindPlot(_plotId, out var plot))
        {
            z = plot.GroundZ - bottom;
        }
        else if (!building.TryFindHandle(_selected, out _))
        {
            z = null;
        }
        else
        {
            // Taken down for the fall, so it does not land on itself
            var height = piece.Bounds is { } box ? box.Size.Z : 0f;
            building.Hide(_selected);
            z = FindRest(piece, prop.Position.X, prop.Position.Y, prop.Position.Z + height, prop.Rotation.Y);
            building.Show(_selected);
            DrawSelection();
        }

        if (z is not { } rest)
        {
            Refused?.Invoke(GhostFit.NoGround);
            return;
        }

        MoveSelected(prop, prop.Position with { Z = rest }, prop.Rotation);
    }

    // The picked piece taken apart into the meshes it is built of (ILocalProps.TryListParts), each a piece of a kit of the
    // catalogue standing where it stood in it. The server takes the piece away and stands the parts in one write.
    public void BreakApart()
    {
        if (_drag != ArchitectDrag.None || IsGroup || !TryFindSelected(out var prop))
            return;

        if (!building.TryFindHandle(_selected, out _))
        {
            BreakRefused?.Invoke(BreakRefusal.GameObject);
            return;
        }

        if (!props.TryListParts(prop.Asset, out var parts) || parts.Count == 0)
        {
            BreakRefused?.Invoke(BreakRefusal.NoParts);
            return;
        }

        if (parts.Count == 1)
        {
            BreakRefused?.Invoke(BreakRefusal.OnePart);
            return;
        }

        if (parts.Count > MostParts)
        {
            BreakRefused?.Invoke(BreakRefusal.TooMany);
            return;
        }

        // The game names a mesh in its own letter case, which need not be the catalogue's
        var byAsset = _catalogue.Values.Where(piece => !PropKeys.IsProp(piece.Key)).GroupBy(piece => piece.Asset, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, prop.Rotation.Y * MathF.PI / 180f);
        var keys = new List<string>(parts.Count);
        var spots = new List<float>(parts.Count * NumbersPerPart);
        foreach (var part in parts)
        {
            if (!IsWhole(part.Scale) || MathF.Abs(prop.Scale - 1f) > ScaleSlack)
            {
                BreakRefused?.Invoke(BreakRefusal.Stretched);
                return;
            }

            if (!byAsset.TryGetValue(part.Mesh, out var piece))
            {
                logger.LogWarning("[CyrodiilRP] {Asset} cannot be taken apart: its part {Mesh} is in no kit of the catalogue.", prop.Asset, part.Mesh);
                BreakRefused?.Invoke(BreakRefusal.NotInCatalogue);
                return;
            }

            Measure(piece);
            var at = prop.Position + Vector3.Transform(part.Position, turn);
            keys.Add(piece.Key);
            spots.AddRange([at.X, at.Y, at.Z, part.Rotation.X, part.Rotation.Y + prop.Rotation.Y, part.Rotation.Z]);
        }

        rpc.SendArchitectBreakApart(_selected, keys.ToArray(), spots.ToArray());
        Deselect();
    }

    private static bool IsWhole(Vector3 scale) =>
        MathF.Abs(scale.X - 1f) <= ScaleSlack && MathF.Abs(scale.Y - 1f) <= ScaleSlack && MathF.Abs(scale.Z - 1f) <= ScaleSlack;

    // The server refused the last change: the picked pieces are where the server last stood them.
    public void ForgetExpected()
    {
        _expected = null;
        _groupExpected.Clear();
        ShowPickedWhereTheyStand();
    }

    // Rotation: pitch, yaw and roll.
    private void Place(string key, Vector3 spot, Vector3 rotation)
    {
        rpc.SendArchitectPlace(key, [spot.X, spot.Y, spot.Z, rotation.Y, rotation.X, rotation.Z]);
        if (_catalogue.TryGetValue(key, out var piece))
        {
            _pickWhenPlaced = new PieceSpot(spot, rotation);
            _pickAsset = piece.Asset;
            _pickAbove = building.HighestPieceId;
        }
    }

    // The picked piece where it was last sent, until the server stands it there.
    private bool TryFindSelected(out Prop prop) => TryFindPicked(_selected, out prop);

    private bool TryFindPicked(long id, out Prop prop)
    {
        if (id == 0 || !building.TryFindPiece(id, out prop))
        {
            prop = default;
            return false;
        }

        var expected = IsGroup ? _groupExpected.GetValueOrDefault(id) : _expected;
        if (expected is not null)
            prop = prop with { Position = expected.Position, Rotation = expected.Rotation };
        return true;
    }

    private bool IsGroup => _others.Count > 0;

    // The pieces whose docking markers are shown, by their catalogue key: what the mouse or the gizmo carries, where it
    // would stand, else the pieces picked where they stand. None out of building.
    public List<PlacedFurniture> ListShownFurniture()
    {
        var shown = new List<PlacedFurniture>();
        if (_tool != ArchitectTool.Build)
            return shown;

        var carrying = _drag is ArchitectDrag.NewPiece or ArchitectDrag.MovePiece or ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn;
        if (carrying && !IsGroup && _carried is { } carried && _spot is { } spot)
        {
            shown.Add(new PlacedFurniture(carried, spot, CarriedRotation.Y));
            return shown;
        }

        foreach (var id in Picked)
        {
            if (building.TryFindPiece(id, out var prop) && KeyOf(prop) is { } key)
                shown.Add(new PlacedFurniture(key, prop.Position, prop.Rotation.Y));
        }

        return shown;
    }

    // Every piece picked, the selected one first.
    private IReadOnlyList<long> Picked => _selected == 0 ? [] : [_selected, .. _others];

    public void Deselect()
    {
        var had = _selected != 0;
        _selected = 0;
        _others.Clear();
        _expected = null;
        _groupExpected.Clear();
        _pending = null;
        ClearSelectionDrawing();
        SelectionChanged?.Invoke(string.Empty);
        if (had)
            GroupChanged?.Invoke([]);
    }

    // These pieces picked, those the world still shows, the last of them the selected one.
    private void SetPicked(IReadOnlyList<long> pieces)
    {
        var shown = pieces.Distinct().Where(id => building.TryFindPiece(id, out _)).ToList();
        if (shown.Count == 0)
        {
            Deselect();
            return;
        }

        _pending = null;
        _expected = null;
        _groupExpected.Clear();
        _selected = shown[^1];
        _others.Clear();
        _others.AddRange(shown.Take(shown.Count - 1));
        foreach (var id in shown)
        {
            if (building.TryFindPiece(id, out var prop) && FindKey(prop.Asset) is { } key)
                Measure(_catalogue[key]);
        }

        DrawSelection();
        SelectionChanged?.Invoke(building.TryFindPiece(_selected, out var selected) ? FindKey(selected.Asset) ?? string.Empty : string.Empty);
        GroupChanged?.Invoke(Picked);
    }

    // A piece clicked with Ctrl or Shift joins what is picked, or leaves it.
    private void TogglePicked(long id)
    {
        // The last is the selected one: a piece added leads, and the one that led still does when another leaves
        var picked = Picked.ToList();
        if (!picked.Remove(id))
            picked.Add(id);
        else if (picked.Remove(_selected))
            picked.Add(_selected);

        SetPicked(picked);
    }

    // The picked pieces moved and turned together: by the same step, turned round the middle of them all. Refused whole when
    // one of them would not fit.
    private void MoveGroup(Vector3 shift, float turn)
    {
        var pivot = GroupMiddle();
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, turn / DegreesPerRadian);
        var moves = new Dictionary<long, PieceSpot>();
        foreach (var id in Picked)
        {
            if (!TryFindPicked(id, out var prop))
            {
                Refused?.Invoke(GhostFit.NoGround);
                return;
            }

            moves[id] = new PieceSpot(pivot + Vector3.Transform(prop.Position - pivot, rotation) + shift, prop.Rotation with { Y = prop.Rotation.Y + turn });
        }

        SendGroup(moves);
    }

    // The picked pieces to these spots together, refused whole when one of them would not fit.
    private bool SendGroup(Dictionary<long, PieceSpot> moves)
    {
        foreach (var (id, spot) in moves)
        {
            if (!TryFindPicked(id, out var prop) || KeyOf(prop) is not { } key)
            {
                Refused?.Invoke(GhostFit.NoGround);
                return false;
            }

            var fit = Judge(_catalogue[key], spot.Position, spot.Rotation.Y);
            if (fit != GhostFit.Fits)
            {
                Refused?.Invoke(fit);
                return false;
            }
        }

        rpc.SendArchitectMoveMany([.. moves.Keys], [.. moves.Values.SelectMany(spot => MoveNumbers(spot))]);
        foreach (var (id, spot) in moves)
            _groupExpected[id] = spot;
        return true;
    }

    private void ShowPickedWhereTheyStand()
    {
        foreach (var id in Picked)
            building.ShowWhereItStands(id);
    }

    // A copy of each picked piece where the drag put it, each placed as a piece out of the drawer is: the originals stay
    // picked.
    private void CopyGroup(Dictionary<long, PieceSpot> spots)
    {
        foreach (var (id, spot) in spots)
        {
            if (TryFindPicked(id, out var prop) && KeyOf(prop) is { } key)
                rpc.SendArchitectPlace(key, MoveNumbers(spot));
        }
    }

    // The middle of the picked pieces' boxes, where they were last sent.
    private Vector3 GroupMiddle()
    {
        var middles = Picked.Select(id => TryFindPicked(id, out var prop) ? MiddleOf(prop) : (Vector3?)null).OfType<Vector3>().ToList();
        return middles.Count == 0 ? Vector3.Zero : middles.Aggregate(Vector3.Zero, (sum, each) => sum + each) / middles.Count;
    }

    // The middle of a piece's box, or its origin while it has not been measured.
    private Vector3 MiddleOf(Prop prop)
    {
        if (KeyOf(prop) is not { } key || _catalogue[key].Bounds is not { } bounds)
            return prop.Position;

        return prop.Position + Vector3.Transform(bounds.Center, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, prop.Rotation.Y * MathF.PI / 180f));
    }

    private string? KeyOf(Prop prop) => FindKey(prop.Asset) is { } key && _catalogue.ContainsKey(key) ? key : null;

    // The marked plot with the page's form. False with nothing marked.
    public bool SaveMarked(string form)
    {
        if (!_marking || _marked is not { } box)
            return false;

        var sign = SignSpot(box, _markFront);
        rpc.SendArchitectMarkPlot([box.FirstTileX, box.FirstTileY, box.Width, box.Depth],
            [box.GroundZ, sign.X, sign.Y, sign.Z, SignYaw(_markFront)], form);
        return true;
    }

    public void ClearMark()
    {
        _marked = null;
        _frontTurned = false;
        Remove(ref _signGhost);
        RemoveShapes(_markShape);
        MarkChanged?.Invoke(0, 0);
    }

    // The game measures a mesh the first time it is carried, and the server keeps the first measurement it gets.
    private void Measure(CataloguePiece piece)
    {
        if (piece.Bounds is not null || !props.TryMeasure(piece.Asset, piece.Scale, out var bounds))
            return;

        // A kit mesh stands tilted upright: its box is the one it fills standing so, which its yaw then turns
        var tilt = IsKitPart(piece.Key) ? UprightOf(piece.Asset) : Vector2.Zero;
        if (tilt != Vector2.Zero)
            bounds = Tilted(bounds, new Vector3(tilt.X, 0f, tilt.Y));

        _catalogue[piece.Key] = piece with { Bounds = bounds };
        rpc.SendArchitectMeasured(piece.Key, [bounds.Min.X, bounds.Min.Y, bounds.Min.Z, bounds.Max.X, bounds.Max.Y, bounds.Max.Z]);
    }

    private void AimPiece(float x, float y)
    {
        if (!props.TryTraceScreen(x, y, Reach, out var trace) || trace.Hit == ScreenHit.Nothing)
        {
            _aimed = null;
            ShowGhost(null);
            return;
        }

        _aimed = trace.Location;
        Redraw();
    }

    // At the last point aimed at, with the turn and the height chosen since.
    private void Redraw()
    {
        if (_aimed is not { } at || _carried is null || !_catalogue.TryGetValue(_carried, out var piece))
        {
            ShowGhost(null);
            return;
        }

        var x = BuildingGrid.Snap(at.X, Step);
        var y = BuildingGrid.Snap(at.Y, Step);
        var bottom = piece.Bounds is { } bounds ? bounds.Min.Z : 0f;
        var z = !Settle && building.TryFindPlot(_plotId, out var plot)
            ? plot.GroundZ - bottom
            : FindRest(piece, x, y, at.Z - bottom, _yaw) ?? at.Z - bottom;
        ShowGhost(new Vector3(x, y, z + _raise));
    }

    // The height the piece's box comes to rest at under the snapped spot, dropped from a little above where the mouse's
    // line hit: on the ground or on the highest thing under its whole footprint, not on whatever the line grazed. Null
    // when it starts inside something or has nothing under it, and the hit stands.
    private float? FindRest(CataloguePiece piece, float x, float y, float hitZ, float yaw)
    {
        var start = new Vector3(x, y, hitZ + RestLift);
        var prop = new Prop(piece.Asset, start, new Vector3(0f, yaw, 0f), piece.Scale);
        return props.FindRest(prop, start, RestDrop, out var rest) == PropRest.Rests ? rest.Z : null;
    }

    private void ShowGhost(Vector3? spot)
    {
        _spot = spot;
        if (spot is not { } position || _carried is null || !_catalogue.TryGetValue(_carried, out var piece))
        {
            Remove(ref _ghost);
            Remove(ref _ghostBox);
            SetFit(_drag == ArchitectDrag.None ? GhostFit.None : GhostFit.NoGround);
            return;
        }

        var prop = new Prop(piece.Asset, position, CarriedRotation, piece.Scale);
        if (_ghost is { } ghost)
            props.Move(ghost, prop.Position, prop.Rotation);
        else
            _ghost = props.Place(prop, collides: false);

        var fit = Judge(piece, position, _yaw);
        SetFit(fit);
        Remove(ref _ghostBox);
        if (piece.Bounds is { } bounds)
            _ghostBox = props.PlaceBox(PieceOutline(bounds, position, _yaw, fit == GhostFit.Fits ? Colour.Fits : Colour.Refused));
    }

    private GhostFit Judge(CataloguePiece piece, Vector3 position, float yaw)
    {
        if (!building.TryFindPlot(_plotId, out var box))
            return GhostFit.Outside;

        // A home is built on anywhere inside: the server keeps a piece within the cells loaded
        if (building.IsHome(_plotId))
            return GhostFit.Fits;

        if (piece.Key == PlotSigns.Key)
            return PlotSigns.Fits(box, position) ? GhostFit.Fits : GhostFit.Outside;

        var fit = piece.Bounds is { } bounds
            ? box.Judge(bounds.Min, bounds.Max, position, yaw)
            : box.Contains(position.X, position.Y) ? position.Z > box.Top ? PlotFit.TooHigh : PlotFit.Fits : PlotFit.Outside;
        return fit switch
        {
            PlotFit.Fits => GhostFit.Fits,
            PlotFit.Outside => GhostFit.Outside,
            PlotFit.TooHigh => GhostFit.TooHigh,
        };
    }

    private void AimMark(float x, float y)
    {
        if (!props.TryTraceScreen(x, y, Reach, out var trace) || trace.Hit == ScreenHit.Nothing)
            return;

        // The land is seldom level: the plot's ground is halfway between where the drag began and where it is
        var box = PlotBox.Between(_markStart, trace.Location, (_markStart.Z + trace.Location.Z) / 2f, MarkHeight);
        _marked = box;
        if (!_frontTurned)
            _markFront = PlotSigns.Facing(box, new Vector2(trace.Origin.X, trace.Origin.Y));
        RemoveShapes(_markShape);
        DrawPlotShape(box, _markShape, MarkSideOpacity);
        DrawSignGhost();
        MarkChanged?.Invoke(box.Width, box.Depth);
    }

    // From under the ground (it reaches down without end) to its top.
    private static BoxOutline PlotOutline(PlotBox box)
    {
        var bottom = box.GroundZ - ShownBelow;
        var center = new Vector3((box.MinX + box.MaxX) / 2f, (box.MinY + box.MaxY) / 2f, (bottom + box.Top) / 2f);
        var half = new Vector3((box.MaxX - box.MinX) / 2f, (box.MaxY - box.MinY) / 2f, (box.Top - bottom) / 2f);
        return Outline(center, half, 0f, Colour.Plot) with { Thickness = PlotLineThickness };
    }

    // The way the sign is turned on a side: the for-sale mesh reads along its own -X, so it is turned back from the side's
    // outward yaw to face out.
    private static float SignYaw(PlotEdge edge) => PlotSigns.YawOf(edge) + SignFacing;

    // The sign at the middle of the side, outside it, its lowest point on the land there: not on what stands on it. A
    // mesh's origin need not be its foot (a hanging sign's is its hook), so its measured bottom is what stands on the land.
    private Vector3 SignSpot(PlotBox box, PlotEdge edge)
    {
        var at = PlotSigns.SpotOn(box, edge);
        var z = props.TryFindGround(at.X, at.Y, box.GroundZ + SignSearch, SignSearch * 2f, out var ground) ? ground : box.GroundZ;
        var bottom = building.SignAsset is { } asset && props.TryMeasure(asset, 1f, out var bounds) ? bounds.Min.Z : 0f;
        return new Vector3(at.X, at.Y, z - bottom);
    }

    private void DrawSignGhost()
    {
        Remove(ref _signGhost);
        if (_marked is not { } box || building.SignAsset is not { } asset)
            return;

        var spot = SignSpot(box, _markFront);
        _signGhost = props.Place(new Prop(asset, spot, new Vector3(0f, SignYaw(_markFront), 0f), 1f), collides: false);
    }

    // R: the plot being marked, or the one built on, gets its front and sign at the next side.
    public void TurnFront()
    {
        if (_drag != ArchitectDrag.None)
            return;

        if (_marking)
        {
            if (_marked is null)
                return;

            _markFront = PlotSigns.Next(_markFront);
            _frontTurned = true;
            DrawSignGhost();
            return;
        }

        if (_tool != ArchitectTool.Build || _selected != 0 || !building.TryFindPlot(_plotId, out var plot)
            || !building.TryFindSign(_plotId, out var sign))
            return;

        var next = PlotSigns.Next(PlotSigns.EdgeOf(plot, new Vector2(sign.X, sign.Y)));
        var spot = SignSpot(plot, next);
        rpc.SendArchitectMoveSign([spot.X, spot.Y, spot.Z, SignYaw(next)]);
    }

    // Rotation: pitch, yaw and roll.
    private void MoveSelected(Prop prop, Vector3 position, Vector3 rotation)
    {
        var key = FindKey(prop.Asset);
        if (key is null || !_catalogue.TryGetValue(key, out var piece))
            return;

        Measure(piece);
        var fit = Judge(_catalogue[key], position, rotation.Y);
        if (fit != GhostFit.Fits)
        {
            Refused?.Invoke(fit);
            return;
        }

        var spot = new PieceSpot(position, rotation);
        rpc.SendArchitectMove(_selected, MoveNumbers(spot));
        _expected = spot;
    }

    // As the server reads a move: x, y, z, the yaw, the pitch and the roll.
    private static float[] MoveNumbers(PieceSpot spot) =>
        [spot.Position.X, spot.Position.Y, spot.Position.Z, spot.Rotation.Y, spot.Rotation.X, spot.Rotation.Z];

    // The game's own outline on each picked mesh, and a green box round it: a piece of furniture is the game's object, which
    // only the box marks. The gizmo stands at the middle of the picked piece's box, or of all the picked pieces.
    private void DrawSelection()
    {
        ClearSelectionDrawing();
        foreach (var id in Picked)
        {
            if (building.TryFindHandle(id, out var handle))
            {
                props.Highlight(handle, highlighted: true);
                _highlighted.Add(handle);
            }

            if (building.TryFindPiece(id, out var prop) && KeyOf(prop) is { } key && _catalogue[key].Bounds is { } bounds)
                _selectionBoxes.Add(props.PlaceBox(PieceOutline(bounds, prop.Position, prop.Rotation.Y, Colour.Picked)));
        }

        if (_selectionBoxes.Count == 0)
            return;

        _gizmoOrigin = IsGroup ? GroupMiddle() : building.TryFindPiece(_selected, out var selected) ? MiddleOf(selected) : GroupMiddle();
        _gizmoShown = true;
    }

    private void ClearSelectionDrawing()
    {
        Unhighlight();
        RemoveAll(_selectionBoxes);
        _gizmoShown = false;
    }

    private void Unhighlight()
    {
        foreach (var handle in _highlighted.Where(building.HoldsHandle))
            props.Highlight(handle, highlighted: false);
        _highlighted.Clear();
    }

    // A drawer's piece and a catalog's prop may share an asset: the one measured already gives the box.
    private string? FindKey(string asset) =>
        _catalogue.Values.Where(p => p.Asset == asset).OrderByDescending(p => p.Bounds is not null).FirstOrDefault()?.Key;

    private void SetFit(GhostFit fit)
    {
        if (fit == _fit)
            return;

        _fit = fit;
        FitChanged?.Invoke(fit);
    }

    private static BoxOutline PieceOutline(PropBounds bounds, Vector3 position, float yaw, Colour colour)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw * MathF.PI / 180f);
        return Outline(position + Vector3.Transform(bounds.Center, turn), bounds.Size / 2f, yaw, colour);
    }

    private static BoxOutline Outline(Vector3 center, Vector3 halfSize, float yaw, Colour colour) =>
        new(center, Vector3.Max(halfSize, Vector3.One), yaw, colour.Red, colour.Green, colour.Blue, LineThickness);

    private void Remove(ref LocalPropHandle? handle)
    {
        if (handle is { } placed)
            props.Remove(placed);

        handle = null;
    }

    private sealed record PendingMove(long Id, string Key, float Yaw, Vector2 Tilt);

    // Rotation: pitch, yaw and roll.
    private sealed record PieceSpot(Vector3 Position, Vector3 Rotation);

    private sealed record CopiedPiece(string Key, Vector3 Rotation);

    private Vector3 CarriedRotation => new(_tilt.X, _yaw, _tilt.Y);

    // Only a kit's part is made lying down. Learning how they stand walks every house's blueprint, so it waits for one.
    private static bool IsKitPart(string key) => key.StartsWith(KitPrefix, StringComparison.Ordinal);

    private Vector2 UprightOf(string asset)
    {
        if (!_uprightLearned)
            LearnUpright();

        return _upright.GetValueOrDefault(asset);
    }

    // The pitch and roll each mesh has most often in the catalogue's houses: a kit made lying down is stood up by its
    // house, and a part placed on its own stands so too.
    private void LearnUpright()
    {
        _uprightLearned = true;
        var seen = new Dictionary<string, Dictionary<Vector2, int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var piece in _catalogue.Values.Where(piece => piece.Asset.StartsWith(FormsPath, StringComparison.Ordinal) && !PropKeys.IsProp(piece.Key)))
        {
            if (!props.TryListParts(piece.Asset, out var parts) || parts.Count < 2)
                continue;

            foreach (var part in parts)
            {
                var tilt = new Vector2(MathF.Round(part.Rotation.X), MathF.Round(part.Rotation.Z));
                var counts = seen.TryGetValue(part.Mesh, out var known) ? known : seen[part.Mesh] = [];
                counts[tilt] = counts.GetValueOrDefault(tilt) + 1;
            }
        }

        foreach (var (mesh, counts) in seen)
        {
            var most = counts.MaxBy(count => count.Value).Key;
            if (most != Vector2.Zero)
                _upright[mesh] = most;
        }
    }

    // The box a mesh's box fills once turned by the rotator (pitch, yaw, roll), as the game's FRotationMatrix turns it.
    private static PropBounds Tilted(PropBounds bounds, Vector3 rotator)
    {
        float sp = MathF.Sin(rotator.X / DegreesPerRadian), cp = MathF.Cos(rotator.X / DegreesPerRadian);
        float sy = MathF.Sin(rotator.Y / DegreesPerRadian), cy = MathF.Cos(rotator.Y / DegreesPerRadian);
        float sr = MathF.Sin(rotator.Z / DegreesPerRadian), cr = MathF.Cos(rotator.Z / DegreesPerRadian);
        var x = new Vector3(cp * cy, cp * sy, sp);
        var y = new Vector3(sr * sp * cy - cr * sy, sr * sp * sy + cr * cy, -sr * cp);
        var z = new Vector3(-(cr * sp * cy + sr * sy), cy * sr - cr * sp * sy, cr * cp);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (var cx in new[] { bounds.Min.X, bounds.Max.X })
        foreach (var cyy in new[] { bounds.Min.Y, bounds.Max.Y })
        foreach (var cz in new[] { bounds.Min.Z, bounds.Max.Z })
        {
            var turned = x * cx + y * cyy + z * cz;
            min = Vector3.Min(min, turned);
            max = Vector3.Max(max, turned);
        }

        return new PropBounds(min, max);
    }

    private void Start()
    {
        building.Changed += RefreshSelection;
        view.Moved += FollowView;
    }

    private void Stop()
    {
        building.Changed -= RefreshSelection;
        view.Moved -= FollowView;
    }

    private void FollowView()
    {
        ShadeAll(_plotShape);
        ShadeAll(_choiceBoxes);
        ShadeAll(_markShape);
        if (_drag != ArchitectDrag.None && _lastPoint is { } point)
            Point(point.X, point.Y);
    }

    // The picked piece's outline and box follow it after the server moved it, and go with it. A piece just placed is
    // picked once it stands.
    private void RefreshSelection(IReadOnlyCollection<long> changed)
    {
        if (_pickWhenPlaced is { } placed && _pickAsset is { } asset && building.TryFindAt(asset, placed.Position, SameSpot, _pickAbove, out var id)
            && FindKey(asset) is { } key)
        {
            _pickWhenPlaced = null;
            _pickAsset = null;
            if (_drag == ArchitectDrag.None)
            {
                SetPicked([id]);
                return;
            }
        }

        if (_selected == 0 || _drag is ArchitectDrag.MovePiece or ArchitectDrag.AxisMove or ArchitectDrag.AxisTurn)
            return;

        // A change to pieces not picked leaves the picked ones, and their outlines, as they are
        if (!Picked.Any(changed.Contains))
            return;

        // Pieces another change took away are picked no more
        var picked = Picked;
        var shown = picked.Where(id => building.TryFindPiece(id, out _)).ToList();
        if (shown.Count != picked.Count)
        {
            SetPicked(shown);
            return;
        }

        if (!building.TryFindPiece(_selected, out var prop))
            return;

        if (_expected is { } expected && IsAt(prop, expected))
            _expected = null;

        foreach (var (moved, spot) in _groupExpected.ToList())
        {
            if (building.TryFindPiece(moved, out var each) && IsAt(each, spot))
                _groupExpected.Remove(moved);
        }

        DrawSelection();
    }

    private static bool IsAt(Prop prop, PieceSpot spot) =>
        Vector3.Distance(prop.Position, spot.Position) <= SameSpot && MathF.Abs(prop.Rotation.X - spot.Rotation.X) <= SameTurn
        && MathF.Abs(prop.Rotation.Y - spot.Rotation.Y) <= SameTurn && MathF.Abs(prop.Rotation.Z - spot.Rotation.Z) <= SameTurn;

    private readonly record struct Colour(byte Red, byte Green, byte Blue)
    {
        public static readonly Colour Plot = new(70, 220, 110);
        public static readonly Colour Fits = new(90, 210, 120);
        public static readonly Colour Refused = new(225, 70, 60);
        public static readonly Colour Picked = new(150, 255, 150);
    }
}
