namespace CyrodiilRP.Server.Movement;

internal enum PlayerMoveOutcome
{
    // Within the cells loaded around the character: the position was written, no load.
    Written,

    // Farther, or in another area: the game loads the destination behind a loading screen.
    Loading,

    // The player has no character in the world to move.
    NoCharacter,
}
