namespace CyrodiilRP.Client.Building;

// Which way the gizmo's arrows and the move keys go, as the page's panel picks it.
internal enum GizmoSpace
{
    // Along the world's axes, snapped to the grid's lines.
    World,

    // Along the picked piece's own turn, by the grid's steps from where it stands.
    Piece,

    // Along the picked piece's own turn, by its own length on each axis: the next piece of a row at any angle.
    PieceSize,
}
