namespace CyrodiilRP.Server.Building;

// A piece of the building catalogue (BuildingSettings.Pieces). Bounds: its box as an architect's game measured the mesh,
// null until one did, since the server cannot read a mesh. FormId: the game's furniture or container it stands as, 0 for a
// mesh. Kit: the kit of house parts it belongs to, empty for none. Collides: whether it blocks whoever walks into it when
// placed, until the architect says otherwise. Light: a light it brings with it, null for none. HomeDoor: a door into the home
// of the plot it stands on. HomeMarker: where one comes into a home, or out of it onto its plot, shown in architect mode
// alone.
internal sealed record Piece(
    string Key,
    string Name,
    PieceCategory Category,
    string Asset,
    float Scale,
    PieceUse Use,
    PieceObject Object,
    uint FormId,
    PieceBounds? Bounds,
    string Kit,
    bool Collides,
    PieceLight? Light,
    bool HomeDoor,
    bool HomeMarker);
