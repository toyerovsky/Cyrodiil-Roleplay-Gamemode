using CyrodiilRP.Data;
using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Faction;
using CyrodiilRP.Server.Players;
using CyrodiilRP.Server.Staff;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Building;

// Who builds where: the staff on duty with abuild on every plot, a player on the plots PlotAccessRules lets them. Asked
// again with every change a player makes, so a builder let go, a faction left or a rank changed stops them at once.
[Service]
internal sealed partial class PlotAccess(Plots plots, Factions factions, StaffRoles roles)
{
    public bool IsStaff(OnlinePlayer player) => player.DutySince is not null && roles.Allows(player, StaffPermissions.Build);

    public bool MayBuild(OnlinePlayer player, PlotRecord plot) => IsStaff(player) || Of(player, plot) != PlotAccessKind.None;

    // A home is built by whoever builds on its plot outside.
    public PlotAccessKind Of(OnlinePlayer player, PlotRecord plot)
    {
        if (player.Character is not { } character || plots.FindOutside(plot) is not { } outside)
            return PlotAccessKind.None;

        plot = outside;

        var ownerFaction = plot.OwnerCharacterId is { } owner && plot.SharedWithFaction ? factions.FindOf(owner)?.Id : null;
        var own = factions.FindMembership(player);
        return PlotAccessRules.Decide(character.Id, plot, plots.IsBuilder(plot.Id, character.Id), ownerFaction, own?.Faction.Id,
            own?.Rank.Allows(FactionPermission.Build) == true);
    }

    public bool IsOwner(OnlinePlayer player, PlotRecord plot) =>
        player.Character is { } character && plots.FindOutside(plot)?.OwnerCharacterId == character.Id;
}
