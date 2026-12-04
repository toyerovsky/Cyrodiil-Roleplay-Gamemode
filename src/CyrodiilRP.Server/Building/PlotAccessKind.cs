namespace CyrodiilRP.Server.Building;

// Why a character may build on a plot, or that they may not.
internal enum PlotAccessKind
{
    // They may not.
    None,

    // The plot is theirs: they bought it.
    Owner,

    // The owner let them build there.
    Invited,

    // The owner shares it with their faction, and the character's rank in it holds Build.
    Faction,
}
