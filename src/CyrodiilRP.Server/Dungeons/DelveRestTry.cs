namespace CyrodiilRP.Server.Dungeons;

// Which spot a game is asked to find the chest's rest under.
internal enum DelveRestTry
{
    // The spot picked for the last kill, its corpse when that lies near where it stood.
    Spot,
    // Where the creature last stood alive, after the spot found no rest.
    Stood,
}
