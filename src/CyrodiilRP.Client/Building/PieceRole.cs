namespace CyrodiilRP.Client.Building;

// What a piece is to architect mode, as the server says in PiecesStood.
internal enum PieceRole
{
    Plain,

    // A home's door marker: standing while architect mode is open alone.
    Marker,

    // A home's shell: never picked, seen through as the architect asks.
    Shell,
}
