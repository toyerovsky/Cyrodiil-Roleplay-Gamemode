namespace CyrodiilRP.Server.Building;

// A prop of the asset catalog on the architect page. Size: x, y and z in centimetres. Picture: its thumbnail's address on
// the catalog's site. Cost: the building materials it takes.
internal sealed record ArchitectPropView(
    string Key,
    string Name,
    string EditorId,
    PropKind Kind,
    int[] Size,
    int Placements,
    string Picture,
    string Description,
    IReadOnlyList<MaterialAmount> Cost);
