namespace CyrodiilRP.Server.Building;

// A line of props.json, as tools/building/import_catalog.py writes it. Size: x, y and z of its mesh's box in
// centimetres. Contents: how many items a container holds, null for a prop that is no container. Script: the game's
// script its form runs, empty for none.
internal sealed record PropEntry(
    string Key,
    string EditorId,
    string Name,
    string Form,
    string Plugin,
    PropType Type,
    string Asset,
    string Category,
    float[] Size,
    int Placements,
    string Picture,
    string[] Keywords,
    string Description,
    int? Contents,
    string Script);
