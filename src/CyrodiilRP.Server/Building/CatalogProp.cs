using System.Numerics;

namespace CyrodiilRP.Server.Building;

// A prop of the asset catalog. Piece: the building piece it is placed as, keyed PropKeys.Of(Key). Size: its mesh's box
// in centimetres. Picture: its thumbnail's path on the catalog's site.
internal sealed record CatalogProp(
    string Key,
    string EditorId,
    string Name,
    string Plugin,
    PropType Type,
    string Category,
    Vector3 Size,
    int Placements,
    string Picture,
    IReadOnlyList<string> Keywords,
    string Description,
    Piece Piece);
