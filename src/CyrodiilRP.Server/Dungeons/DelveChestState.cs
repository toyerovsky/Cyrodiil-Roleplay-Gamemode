namespace CyrodiilRP.Server.Dungeons;

internal enum DelveChestState
{
    // The run was set to fill anew, and the game's own refill of its interior has not landed yet.
    Waiting,
    // The run's creatures are not all dead, and there is no chest yet.
    Fighting,
    // The last creature fell, and its corpse is let lie still before its spot is taken.
    Settling,
    // One player's game is asked where the chest comes to rest at the spot.
    Placing,
    // The chest stands, and each character of the run may take their share.
    Open,
    // The interior or the token is not there, so the run has no chest.
    None,
}
