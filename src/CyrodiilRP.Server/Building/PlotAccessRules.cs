namespace CyrodiilRP.Server.Building;

// Who may build on a player's plot, the staff on duty aside. On a plot nobody owns only the builders the staff let build
// there do: a plot for an event.
internal static class PlotAccessRules
{
    // OwnerFaction: the faction the owner is in now, null for none. OwnFaction: the character's, and RankBuilds whether
    // their rank in it holds Build.
    public static PlotAccessKind Decide(long character, PlotRecord plot, bool invited, long? ownerFaction, long? ownFaction, bool rankBuilds)
    {
        if (plot.OwnerCharacterId is not { } owner)
            return invited ? PlotAccessKind.Invited : PlotAccessKind.None;

        if (owner == character)
            return PlotAccessKind.Owner;

        if (invited)
            return PlotAccessKind.Invited;

        return plot.SharedWithFaction && ownerFaction is { } shared && ownFaction == shared && rankBuilds
            ? PlotAccessKind.Faction
            : PlotAccessKind.None;
    }
}
