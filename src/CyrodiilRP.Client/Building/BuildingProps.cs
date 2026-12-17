using System.Numerics;
using CyrodiilRP.Common.Building;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Props;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// The plots' signs and the pieces on them near the character, as meshes this game alone stands: the server says which
// plots are near, each one's pieces once and then only the pieces a change placed, moved or took away. A piece moved is
// moved, not stood again. A mesh this game stands stays through a load, so after every new pawn the server is asked
// again, and a plot it no longer lists comes down with its pieces. A piece of furniture or a container is the game's own
// object, which the game shows: it is only known here by its ref id. Architect mode hides a mesh while it is carried. A
// piece of the game's lights shines and burns as its blueprint does: the SDK's prop stands its light and flame. A piece
// that brings a light of its own (a fire of the remaster's) stands it too.
[Service]
internal sealed partial class BuildingProps(ILocalProps props, PawnWatch pawn, RpcHandlers rpc, ILogger logger)
{
    // A plot's first tile x and y, width, depth, ground, height, its sign's x, y, z and yaw, and 1 for a plot outside, 0
    // for a home.
    private const int NumbersPerPlot = 11;

    // A piece's x, y, z, pitch, yaw, roll, scale, 1 where it collides, its light's red, green, blue and reach, and its role
    // (PieceRole).
    private const int NumbersPerPiece = 13;

    // A home's shell seen through in architect mode: the engine's translucent debug material, in the colour of old plaster.
    private const string GhostMaterial = "/Engine/EngineDebugMaterials/M_SimpleUnlitTranslucent.M_SimpleUnlitTranslucent";
    private static readonly Vector4 GhostColour = new(0.85f, 0.78f, 0.62f, 1f);
    private const float Opaque = 1f;

    // A piece's own light stands this far over its origin, in centimetres, at the heart of a fire, as bright as an eighth of
    // a candela a game unit of its reach, and casts shadows so it stays inside the walls round it.
    private const float LightOverOrigin = 40f;
    private const float CandelasPerCentimetre = 1f / 8f / BuildingGrid.CentimetresPerUnit;
    private const bool LightShadows = true;

    private readonly Dictionary<long, StandingPlot> _plots = [];

    private readonly Dictionary<long, StandingPiece> _pieces = [];

    // Whether the homes' door markers stand: while architect mode is open.
    private bool _showMarkers;

    // How much of a home's shell shows in architect mode, from 0 to 1 (Opaque: as it is).
    private float _shellOpacity = Opaque;

    // The pawn (PawnWatch.Number) the server was last asked for.
    private int _askedFor;

    public IEnumerable<long> PlotIds => _plots.Keys;

    // The asset the plots' signs stand as, null until the server sent the plots here.
    public string? SignAsset { get; private set; }

    private long _buildingOn;

    // The highest id of the pieces here, so a piece placed after it is told from one that stood there already.
    public long HighestPieceId => _pieces.Count == 0 ? 0 : _pieces.Keys.Max();

    public bool TryFindSign(long plotId, out Vector3 position)
    {
        position = default;
        if (!_plots.TryGetValue(plotId, out var plot))
            return false;

        position = plot.Sign.Position;
        return true;
    }

    // A home: no tiles and no sign, built on anywhere inside.
    public bool IsHome(long id) => _plots.TryGetValue(id, out var plot) && plot.IsHome;

    public bool TryFindPlot(long id, out PlotBox box)
    {
        box = default;
        if (!_plots.TryGetValue(id, out var plot))
            return false;

        box = plot.Box;
        return true;
    }

    public bool TryFindPiece(LocalPropHandle handle, out long id)
    {
        foreach (var (pieceId, piece) in _pieces)
        {
            if (piece.Handle == handle)
            {
                id = pieceId;
                return true;
            }
        }

        id = 0;
        return false;
    }

    // Raised once the server's pieces are stood, with the ids of those that came, changed or went, so what points at one
    // finds it again.
    public event Action<IReadOnlyCollection<long>>? Changed;

    public bool TryFindHandle(long id, out LocalPropHandle handle)
    {
        handle = default;
        if (!_pieces.TryGetValue(id, out var piece) || piece.Handle is not { } standing)
            return false;

        handle = standing;
        return true;
    }

    public bool HoldsHandle(LocalPropHandle handle) => _pieces.Values.Any(piece => piece.Handle == handle);

    // A piece of this asset standing at the spot with an id above the one given, as the server stood it: the one just
    // placed there, even over a copy of itself.
    public bool TryFindAt(string asset, Vector3 position, float within, long above, out long id)
    {
        foreach (var (pieceId, piece) in _pieces)
        {
            if (pieceId > above && piece.Prop.Asset == asset && Vector3.Distance(piece.Prop.Position, position) <= within)
            {
                id = pieceId;
                return true;
            }
        }

        id = 0;
        return false;
    }

    public bool TryFindByReference(uint refId, out long id)
    {
        foreach (var (pieceId, piece) in _pieces)
        {
            if (piece.RefId == refId && refId != 0)
            {
                id = pieceId;
                return true;
            }
        }

        id = 0;
        return false;
    }

    // Where the piece shows while architect mode carries it with others, its place kept until the server moves it.
    public void ShowAt(long id, Vector3 position, Vector3 rotation)
    {
        if (!_pieces.TryGetValue(id, out var piece) || piece.Handle is not { } handle)
            return;

        props.Move(handle, position, rotation);
        if (piece.LightHandle is { } light)
            props.Move(light, position + new Vector3(0f, 0f, LightOverOrigin), Vector3.Zero);
    }

    // Back where the server last stood it.
    public void ShowWhereItStands(long id)
    {
        if (_pieces.TryGetValue(id, out var piece))
            ShowAt(id, piece.Prop.Position, piece.Prop.Rotation);
    }

    // A piece of furniture, a container or a door: the game's own object, not a mesh of this game's.
    public bool IsGameObject(long id) => _pieces.TryGetValue(id, out var piece) && piece.RefId != 0;

    public bool TryFindPiece(long id, out Prop piece)
    {
        piece = _pieces.TryGetValue(id, out var standing) ? standing.Prop : default;
        return standing is not null;
    }

    // Taken down while architect mode carries it, so the line under the mouse passes through it.
    public void Hide(long id)
    {
        if (!_pieces.TryGetValue(id, out var piece) || piece.Handle is null)
            return;

        _pieces[id] = TakeDown(piece);
    }

    // Stood again where the server last said, after a carry.
    public void Show(long id)
    {
        if (_pieces.TryGetValue(id, out var piece) && piece.Handle is null && piece.RefId == 0)
            _pieces[id] = Stand(piece);
    }

    // Sign: where its sale sign stands, as a piece of its own (SignIdOf) while it is shown.
    private sealed record StandingPlot(PlotBox Box, Prop Sign, PlotRole Role)
    {
        public bool IsHome => Role == PlotRole.Home;
    }

    // PlotId: the plot it stands on. Handle: null while architect mode carries it, and for the game's own object (RefId).
    // Collides: it blocks whoever walks into it. Light: the light it brings, null for none, and LightHandle that light while
    // it stands.
    private sealed record StandingPiece(long PlotId, Prop Prop, LocalPropHandle? Handle, uint RefId, bool Collides, PropLight? Light,
        LocalPropHandle? LightHandle, PieceRole Role);

    // The homes' door markers stand while architect mode is open, so an architect moves them, and nobody else sees them.
    public void ShowMarkers(bool show)
    {
        if (_showMarkers == show)
            return;

        _showMarkers = show;
        var changed = new List<long>();
        foreach (var (id, piece) in _pieces.ToList())
        {
            if (piece.Role != PieceRole.Marker)
                continue;

            _pieces[id] = show ? Stand(piece) : TakeDown(piece);
            changed.Add(id);
        }

        if (!show)
            SeeShellsThrough(Opaque);
        if (changed.Count > 0)
            Changed?.Invoke(changed);
    }

    // A home's shell seen through as much as the architect asks, while architect mode is open: drawn in a translucent
    // colour below Opaque, in its own materials at it.
    public void SeeShellsThrough(float opacity)
    {
        _shellOpacity = Math.Clamp(opacity, 0f, Opaque);
        foreach (var piece in _pieces.Values)
        {
            if (piece.Role == PieceRole.Shell && piece.Handle is { } handle)
                Ghost(handle);
        }
    }

    private void Ghost(LocalPropHandle handle)
    {
        if (_shellOpacity >= Opaque)
        {
            props.ClearSurface(handle);
            return;
        }

        props.SetSurface(handle, new PropSurface
        {
            Material = GhostMaterial,
            Vectors = [new SurfaceVector("Color", null, GhostColour with { W = _shellOpacity }), new SurfaceVector("GizmoColor", null, GhostColour with { W = _shellOpacity })],
            Scalars = [new SurfaceScalar("Opacity", null, _shellOpacity)],
        });
    }

    // A plot's sign is picked and carried in architect mode as a piece whose id is the plot's, negated: a piece's id is
    // always above 0. The server moves the sign for it, and refuses to remove it or take it with others.
    public static long SignIdOf(long plotId) => -plotId;

    public static bool IsSign(long pieceId) => pieceId < 0;

    // The plot architect mode builds on, 0 for none: its sign stands while building there even when the plot is not for sale.
    public void BuildOn(long plotId)
    {
        if (_buildingOn == plotId)
            return;

        _buildingOn = plotId;
        var changed = StandSigns();
        if (changed.Count > 0)
            Changed?.Invoke(changed);
    }

    // Each plot outside with its sign shown stands it, one not shown takes it down; a sign moved is stood again.
    private List<long> StandSigns()
    {
        var changed = new List<long>();
        foreach (var (plotId, plot) in _plots)
        {
            var id = SignIdOf(plotId);
            var shown = plot.Role == PlotRole.Outside || (plot.Role == PlotRole.OutsideNoSign && plotId == _buildingOn);
            var standing = _pieces.GetValueOrDefault(id);
            if (shown && standing is not null && standing.Prop == plot.Sign)
                continue;
            if (!shown && standing is null)
                continue;

            if (standing is not null)
            {
                TakeDown(standing);
                _pieces.Remove(id);
            }

            if (shown)
                _pieces[id] = Stand(new StandingPiece(plotId, plot.Sign, null, 0, Collides: true, null, null, PieceRole.Plain));
            changed.Add(id);
        }

        return changed;
    }

    // A door marker only while architect mode is open. A home's shell is never picked by architect mode, which picks through it.
    private StandingPiece Stand(StandingPiece piece)
    {
        if (piece.Role == PieceRole.Marker && !_showMarkers)
            return piece;

        var handle = props.Place(piece.Prop, collides: piece.Collides);
        if (piece.Role == PieceRole.Shell)
        {
            props.SetPickable(handle, pickable: false);
            if (_shellOpacity < Opaque)
                Ghost(handle);
        }

        return piece with { Handle = handle, LightHandle = piece.Light is { } light ? props.PlaceLight(light) : null };
    }

    private StandingPiece TakeDown(StandingPiece piece)
    {
        if (piece.Handle is { } handle)
            props.Remove(handle);
        if (piece.LightHandle is { } light)
            props.Remove(light);
        return piece with { Handle = null, LightHandle = null };
    }

    private PlotRole PlotRoleOf(float number) => number switch
    {
        0f => PlotRole.Home,
        1f => PlotRole.Outside,
        2f => PlotRole.OutsideNoSign,
        _ => LogUnknownPlotRole(number),
    };

    private PlotRole LogUnknownPlotRole(float number)
    {
        logger.LogError("[CyrodiilRP] The server sent a plot of role {Role}, which is none.", number);
        return PlotRole.Outside;
    }

    private PieceRole RoleOf(float number) => number switch
    {
        0f => PieceRole.Plain,
        1f => PieceRole.Marker,
        2f => PieceRole.Shell,
        _ => LogUnknownRole(number),
    };

    private PieceRole LogUnknownRole(float number)
    {
        logger.LogError("[CyrodiilRP] The server sent a piece of role {Role}, which is none.", number);
        return PieceRole.Plain;
    }

    private void Start()
    {
        rpc.PlotsArrived += OnPlotsArrived;
        rpc.PiecesStood += OnPiecesStood;
        rpc.PiecesGone += OnPiecesGone;
    }

    private void Stop()
    {
        rpc.PlotsArrived -= OnPlotsArrived;
        rpc.PiecesStood -= OnPiecesStood;
        rpc.PiecesGone -= OnPiecesGone;
        foreach (var piece in _pieces.Values)
            TakeDown(piece);

        _plots.Clear();
        _pieces.Clear();
    }

    private void Update()
    {
        if (!pawn.InWorld || pawn.Number == _askedFor)
            return;

        _askedFor = pawn.Number;
        rpc.SendAskBuilding();
    }

    private void OnPlotsArrived(string signAsset, long[] ids, float[] numbers)
    {
        SignAsset = signAsset;
        if (numbers.Length != ids.Length * NumbersPerPlot)
        {
            logger.LogError("[CyrodiilRP] The server sent {Count} numbers for {Plots} plots here, which is not {PerPlot} a plot.",
                numbers.Length, ids.Length, NumbersPerPlot);
            return;
        }

        var wanted = new Dictionary<long, StandingPlot>();
        for (var index = 0; index < ids.Length; index++)
        {
            var at = index * NumbersPerPlot;
            var box = new PlotBox((int)numbers[at], (int)numbers[at + 1], (int)numbers[at + 2], (int)numbers[at + 3], numbers[at + 4], numbers[at + 5]);
            var sign = new Prop(signAsset, new Vector3(numbers[at + 6], numbers[at + 7], numbers[at + 8]), new Vector3(0f, numbers[at + 9], 0f), 1f);
            wanted[ids[index]] = new StandingPlot(box, sign, PlotRoleOf(numbers[at + 10]));
        }

        _plots.Clear();
        foreach (var (id, plot) in wanted)
            _plots[id] = plot;

        var gone = _pieces.Where(pair => !wanted.ContainsKey(pair.Value.PlotId)).Select(pair => pair.Key).ToList();
        foreach (var id in gone)
        {
            TakeDown(_pieces[id]);
            _pieces.Remove(id);
        }

        var changed = gone.Concat(StandSigns()).Distinct().ToList();
        if (changed.Count > 0)
            Changed?.Invoke(changed);
    }

    private void OnPiecesStood(long plot, long[] ids, string[] assets, float[] numbers, long[] references)
    {
        if (assets.Length != ids.Length || references.Length != ids.Length || numbers.Length != ids.Length * NumbersPerPiece)
        {
            logger.LogError("[CyrodiilRP] The server sent {Assets} assets and {Count} numbers for {Pieces} pieces here, which is not one asset and {PerPiece} numbers a piece.",
                assets.Length, numbers.Length, ids.Length, NumbersPerPiece);
            return;
        }

        var changed = new List<long>(ids.Length);
        for (var index = 0; index < ids.Length; index++)
        {
            var at = index * NumbersPerPiece;
            var prop = new Prop(assets[index], new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]),
                new Vector3(numbers[at + 3], numbers[at + 4], numbers[at + 5]), numbers[at + 6]);
            var reach = numbers[at + 11];
            PropLight? light = reach > 0f
                ? new PropLight(prop.Position + new Vector3(0f, 0f, LightOverOrigin), (byte)numbers[at + 8], (byte)numbers[at + 9], (byte)numbers[at + 10],
                    reach * CandelasPerCentimetre, reach, LightShadows)
                : null;
            var wanted = new StandingPiece(plot, prop, null, (uint)references[index], numbers[at + 7] > 0f, light, null, RoleOf(numbers[at + 12]));
            if (Apply(ids[index], wanted))
                changed.Add(ids[index]);
        }

        if (changed.Count > 0)
            Changed?.Invoke(changed);
    }

    // False when it stands so already. A piece only moved or turned is moved, and one architect mode carries stays down.
    private bool Apply(long id, StandingPiece wanted)
    {
        if (!_pieces.TryGetValue(id, out var standing))
        {
            _pieces[id] = wanted.RefId == 0 ? Stand(wanted) : wanted;
            return true;
        }

        if (standing with { Handle = null, LightHandle = null } == wanted)
            return false;

        if (IsAlike(standing, wanted))
        {
            _pieces[id] = wanted with { Handle = standing.Handle, LightHandle = standing.LightHandle };
            ShowWhereItStands(id);
            return true;
        }

        var carried = standing.RefId == 0 && standing.Handle is null;
        TakeDown(standing);
        _pieces[id] = wanted.RefId == 0 && !carried ? Stand(wanted) : wanted;
        return true;
    }

    // The same piece in another place or turn: its mesh, size, collision, game object and light all as they were.
    private static bool IsAlike(StandingPiece one, StandingPiece other) =>
        one.PlotId == other.PlotId && one.Prop.Asset == other.Prop.Asset && one.Prop.Scale == other.Prop.Scale && one.RefId == other.RefId
        && one.Collides == other.Collides && one.Role == other.Role && (one.Light is { } light ? other.Light is { } next && light with { Position = next.Position } == next : other.Light is null);

    private void OnPiecesGone(long[] ids)
    {
        var gone = new List<long>(ids.Length);
        foreach (var id in ids)
        {
            if (!_pieces.Remove(id, out var piece))
                continue;

            TakeDown(piece);
            gone.Add(id);
        }

        if (gone.Count > 0)
            Changed?.Invoke(gone);
    }
}
