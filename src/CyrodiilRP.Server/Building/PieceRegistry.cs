using System.Diagnostics.CodeAnalysis;
using System.Numerics;

namespace CyrodiilRP.Server.Building;

// The building catalogue by key: the drawer's pieces in their order, then the asset catalog's props once they are read.
// Update thread only.
internal sealed class PieceRegistry
{
    // A mesh no piece of the game's comes near: a box past it is a client's garbage, not a measurement.
    private const float MostReach = 100_000f;

    private readonly List<string> _drawer;

    private readonly List<string> _props = [];

    private readonly Dictionary<string, Piece> _pieces;

    public PieceRegistry(IEnumerable<PieceSettings> settings)
    {
        var pieces = settings.Select(s => new Piece(s.Key, s.Name, s.Category, s.Asset, s.Scale, s.Use, s.Object, s.ReadForm(), null, s.Kit, s.Collides,
            s.Light?.ToLight(), s.HomeDoor, s.HomeMarker)).ToList();
        _drawer = pieces.Select(p => p.Key).ToList();
        _pieces = pieces.ToDictionary(p => p.Key, StringComparer.Ordinal);
    }

    // The drawer's pieces, in the order of the config.
    public IReadOnlyList<Piece> Drawer => _drawer.Select(key => _pieces[key]).ToList();

    public IReadOnlyList<Piece> All => _drawer.Concat(_props).Select(key => _pieces[key]).ToList();

    // The config's check keeps PropKeys.Prefix out of the drawer's keys, so a prop's key is never taken.
    public void AddProps(IEnumerable<Piece> props)
    {
        foreach (var prop in props)
        {
            if (!_pieces.TryAdd(prop.Key, prop))
                throw new InvalidOperationException($"The building catalogue has '{prop.Key}' twice.");
            _props.Add(prop.Key);
        }
    }

    public bool TryFind(string key, [NotNullWhen(true)] out Piece? piece) => _pieces.TryGetValue(key, out piece);

    // The first measurement of a piece stands. False for one outside the catalogue or a box no mesh has.
    public bool Measure(string key, Vector3 min, Vector3 max)
    {
        if (!_pieces.TryGetValue(key, out var piece) || !IsBox(min, max))
            return false;

        if (piece.Bounds is null)
            _pieces[key] = piece with { Bounds = new PieceBounds(min, max) };

        return true;
    }

    private static bool IsBox(Vector3 min, Vector3 max)
    {
        if (!IsFinite(min) || !IsFinite(max))
            return false;

        var reach = Vector3.Max(Vector3.Abs(min), Vector3.Abs(max));
        return min.X <= max.X && min.Y <= max.Y && min.Z <= max.Z
            && reach.X < MostReach && reach.Y < MostReach && reach.Z < MostReach;
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
