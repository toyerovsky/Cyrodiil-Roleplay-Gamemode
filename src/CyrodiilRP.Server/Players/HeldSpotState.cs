namespace CyrodiilRP.Server.Players;

internal enum HeldSpotState
{
    // The player's game has joined an area and not yet said where it stands: the server still has the place from before.
    Unreported,

    // Not standing still yet: the spot is taken once it does, two checks in a row.
    Moving,

    // Standing still: a move past the slack is put back.
    Settled,
}
