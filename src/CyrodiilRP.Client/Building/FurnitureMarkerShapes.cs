using System.Numerics;
using CyrodiilRP.Common.Building;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Props;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// The game's own furniture marker meshes where it docks a character on the furniture architect mode carries or has picked
// (lying down or sitting, the way they face), and so where it puts them back as they get up. Drawn in wireframe, as the
// Construction Set draws their capsule, so the capsule does not hide the figure or the furniture. Drawn again only when what
// is shown changes. Game thread only.
[Service]
internal sealed partial class FurnitureMarkerShapes(ILocalProps props, RpcHandlers rpc, ILogger logger)
{
    // A move this small is not drawn again.
    private const float SameSpot = 1f;
    private const float SameYaw = 0.5f;

    private const int NumbersPerMarker = 5;

    private const string Wireframe = "/Engine/EngineDebugMaterials/WireframeMaterial.WireframeMaterial";
    private static readonly Vector4 MarkerColour = new(0.25f, 0.95f, 0.35f, 1f);

    // The markers of each piece of furniture by its catalogue key, as the server sent them.
    private readonly Dictionary<string, IReadOnlyList<FurnitureMarker>> _markers = new(StringComparer.Ordinal);

    private readonly List<LocalPropHandle> _drawn = [];
    private IReadOnlyList<PlacedFurniture> _shown = [];

    private void Start() => rpc.ArchitectFurnitureMarkersArrived += OnMarkers;

    private void Stop()
    {
        rpc.ArchitectFurnitureMarkersArrived -= OnMarkers;
        Clear();
    }

    public void Show(IReadOnlyList<PlacedFurniture> furniture)
    {
        var wanted = furniture.Where(each => _markers.ContainsKey(each.Key)).ToList();
        if (IsSame(wanted, _shown))
            return;

        Clear();
        _shown = wanted;
        foreach (var each in wanted)
        {
            foreach (var marker in _markers[each.Key])
            {
                var handle = props.Place(new Prop(FurnitureMarker.AssetOf(marker.Kind), marker.PositionAt(each.Position, each.Yaw),
                    new Vector3(0f, marker.YawAt(each.Yaw), 0f), 1f), collides: false);
                props.SetPickable(handle, pickable: false);
                props.SetSurface(handle, new PropSurface { Material = Wireframe, Vectors = [new SurfaceVector("Color", null, MarkerColour)] });
                _drawn.Add(handle);
            }
        }
    }

    private void OnMarkers(string[] pieces, int[] counts, float[] numbers)
    {
        if (counts.Length != pieces.Length || counts.Any(count => count <= 0) || numbers.Length != counts.Sum() * NumbersPerMarker)
        {
            logger.LogError("[CyrodiilRP] The server sent furniture markers of {Pieces} pieces, {Counts} counts and {Numbers} numbers, which do not match.",
                pieces.Length, counts.Length, numbers.Length);
            return;
        }

        var at = 0;
        for (var index = 0; index < pieces.Length; index++)
        {
            var markers = new List<FurnitureMarker>(counts[index]);
            for (var each = 0; each < counts[index]; each++, at += NumbersPerMarker)
            {
                var kind = (int)numbers[at + 4];
                if (!FurnitureMarker.Kinds.Contains(kind))
                {
                    logger.LogError("[CyrodiilRP] The server sent a furniture marker of kind {Kind} for '{Piece}', which the game has no mesh of.",
                        kind, pieces[index]);
                    continue;
                }

                markers.Add(new FurnitureMarker(new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]), numbers[at + 3], kind));
            }

            _markers[pieces[index]] = markers;
        }
    }

    private void Clear()
    {
        foreach (var handle in _drawn)
            props.Remove(handle);
        _drawn.Clear();
        _shown = [];
    }

    private static bool IsSame(IReadOnlyList<PlacedFurniture> one, IReadOnlyList<PlacedFurniture> other) =>
        one.Count == other.Count && one.Zip(other).All(pair => pair.First.Key == pair.Second.Key
            && Vector3.Distance(pair.First.Position, pair.Second.Position) < SameSpot && MathF.Abs(pair.First.Yaw - pair.Second.Yaw) < SameYaw);
}
