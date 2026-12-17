using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data.Building;

namespace CyrodiilRP.Server.Building;

// The asset catalog's props by their catalog key, as props.json ships them. Never changes once read, so any thread may
// read it.
internal sealed class CatalogPropRegistry
{
    public const string Resource = "props.json";

    // Where a prop's picture is: the catalog's site, which serves its thumbnails to anyone.
    public const string Site = "https://catalog.obmp.readym.io/";

    // The only plugin whose form ids are the game's own: a DLC's form id needs its load order, which the file has not.
    private const string BaseGame = "Oblivion.esm";

    // The doors the game animates where they stand are named so (AnvilDoorMCAnim01): any other may lead elsewhere.
    private const string AnimatedDoor = "Anim";

    private const int Dimensions = 3;

    // The game's own size: the catalog measured every prop so.
    private const float Scale = 1f;

    private readonly Dictionary<string, CatalogProp> _props;

    private CatalogPropRegistry(List<CatalogProp> props, string game)
    {
        All = props;
        Game = game;
        _props = props.ToDictionary(p => p.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<CatalogProp> All { get; }

    // The game build the catalog read.
    public string Game { get; }

    public bool TryFind(string key, [NotNullWhen(true)] out CatalogProp? prop) => _props.TryGetValue(key, out prop);

    public static CatalogPropRegistry LoadShipped()
    {
        using var stream = typeof(CatalogPropRegistry).Assembly.GetManifestResourceStream(Resource)
                           ?? throw new InvalidOperationException($"The server was built without {Resource}.");
        using var reader = new StreamReader(stream);
        return Load(reader.ReadToEnd());
    }

    // A broken file is the build's own mistake: it stops the load rather than leaving a prop out.
    public static CatalogPropRegistry Load(string json)
    {
        var file = JsonSerializer.Deserialize(json, PropJson.Default.PropFile)
                   ?? throw new InvalidOperationException($"{Resource} is empty.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var props = new List<CatalogProp>(file.Props.Count);
        foreach (var entry in file.Props)
        {
            Check(entry, keys);
            var kind = ObjectOf(entry);
            var formId = kind == PieceObject.Mesh ? 0u : uint.Parse(entry.Form, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var piece = new Piece(PropKeys.Of(entry.Key), entry.Name, PieceCategory.Props, entry.Asset, Scale, PieceUse.Any, kind, formId, null,
                string.Empty, CollidesOf(entry.Type), null, HomeDoor: false, HomeMarker: false);
            props.Add(new CatalogProp(entry.Key, entry.EditorId, entry.Name, entry.Plugin, entry.Type, entry.Category,
                new Vector3(entry.Size[0], entry.Size[1], entry.Size[2]), entry.Placements, entry.Picture, entry.Keywords, entry.Description, piece));
        }

        return new CatalogPropRegistry(props, file.Game);
    }

    // What a prop stands as. A container with something in it stays a mesh, so placing it gives nobody the game's loot. A
    // form with a script of its own stays one too: the platform opens and shuts a door by activating it, which runs its
    // script.
    public static PieceObject ObjectOf(PropEntry entry)
    {
        if (entry.Plugin != BaseGame || entry.Script.Length > 0)
            return PieceObject.Mesh;

        return entry.Type switch
        {
            PropType.Furniture => PieceObject.Furniture,
            PropType.Container => entry.Contents == 0 ? PieceObject.Container : PieceObject.Mesh,
            PropType.Door => entry.EditorId.Contains(AnimatedDoor, StringComparison.OrdinalIgnoreCase) ? PieceObject.Door : PieceObject.Mesh,
            PropType.Static or PropType.Activator or PropType.Light or PropType.Flora or PropType.Tree => PieceObject.Mesh,
        };
    }

    // The game's plants are walked through: a field of potatoes is no wall.
    public static bool CollidesOf(PropType type) => type switch
    {
        PropType.Flora => false,
        PropType.Static or PropType.Activator or PropType.Container or PropType.Door or PropType.Furniture or PropType.Light or PropType.Tree => true,
    };

    private static void Check(PropEntry entry, HashSet<string> keys)
    {
        if (string.IsNullOrWhiteSpace(entry.Key) || PropKeys.Of(entry.Key).Length > PlotBook.MostPieceLength || !keys.Add(entry.Key))
            throw new InvalidOperationException($"{Resource}: every key must be set, unique and short enough to keep ('{entry.Key}').");

        if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.Asset) || entry.Size is not { Length: Dimensions }
            || !uint.TryParse(entry.Form, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _) || !Enum.IsDefined(entry.Type))
            throw new InvalidOperationException($"{Resource}: '{entry.Key}' needs a name, an asset, a size, a form id in hex and a type.");

        if ((entry.Type == PropType.Container) != (entry.Contents is not null))
            throw new InvalidOperationException($"{Resource}: '{entry.Key}' must say what it holds when it is a container, and only then.");
    }
}
