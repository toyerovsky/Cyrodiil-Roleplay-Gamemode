namespace CyrodiilRP.Client.Building;

// What the mouse carries in architect mode.
internal enum ArchitectDrag
{
    None,

    // A piece out of the drawer.
    NewPiece,

    // A piece standing on the plot.
    MovePiece,

    // The corner of a new plot, from where the drag began.
    MarkPlot,

    // The picked piece, or pieces, along one axis of the gizmo.
    AxisMove,

    // The picked piece, or pieces, turned round one ring of the gizmo.
    AxisTurn,

    // A box on the screen from where the drag began over the plot: the pieces in it are picked.
    BoxSelect,
}
