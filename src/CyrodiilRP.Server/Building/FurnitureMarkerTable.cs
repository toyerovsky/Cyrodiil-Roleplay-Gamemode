using System.Globalization;
using System.Numerics;
using System.Text.Json;
using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Server.Building;

// The game's furniture markers by the furniture's form, as furniture-markers.json ships them. Read once; never changes, so
// any thread may read it.
internal static class FurnitureMarkerTable
{
    public const string Resource = "furniture-markers.json";

    private static readonly Lazy<IReadOnlyDictionary<uint, IReadOnlyList<FurnitureMarker>>> Shipped = new(() => Read(ReadResource()));

    public static IReadOnlyList<FurnitureMarker> Of(uint form) => Shipped.Value.GetValueOrDefault(form) ?? [];

    public static IReadOnlyDictionary<uint, IReadOnlyList<FurnitureMarker>> Read(string json)
    {
        using var document = JsonDocument.Parse(json);
        var table = new Dictionary<uint, IReadOnlyList<FurnitureMarker>>();
        foreach (var furniture in document.RootElement.EnumerateObject())
        {
            var form = uint.Parse(furniture.Name, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var markers = furniture.Value.GetProperty("markers").EnumerateArray().Select(marker => new FurnitureMarker(
                new Vector3(marker.GetProperty("x").GetSingle(), marker.GetProperty("y").GetSingle(), marker.GetProperty("z").GetSingle()),
                marker.GetProperty("yaw").GetSingle(),
                marker.GetProperty("kind").GetInt32())).ToList();
            if (markers.Count == 0 || markers.Any(marker => !FurnitureMarker.Kinds.Contains(marker.Kind)))
                throw new InvalidOperationException($"{Resource} gives furniture {furniture.Name} no markers, or one of no kind the game has.");
            table[form] = markers;
        }

        return table;
    }

    private static string ReadResource()
    {
        using var stream = typeof(FurnitureMarkerTable).Assembly.GetManifestResourceStream(Resource)
                           ?? throw new InvalidOperationException($"The server was built without {Resource}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
