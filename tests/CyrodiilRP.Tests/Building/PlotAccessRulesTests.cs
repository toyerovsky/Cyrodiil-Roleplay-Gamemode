using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PlotAccessRulesTests
{
    private const long Owner = 7;
    private const long Friend = 8;
    private const long Guild = 30;
    private const long OtherGuild = 31;

    private static PlotRecord Plot(long? owner, bool shared) =>
        new(1, "L_Tamriel", new PlotBox(0, 0, 10, 4, 100f, 1500f), PlotKind.Residential, 5000, 100, owner, Vector3.Zero, 0f, shared, ForSale: owner is null, HomeOf: null,
            Interior: null);

    [Fact]
    public void The_owner_builds_on_their_plot_and_on_one_nobody_owns_only_the_builders_the_staff_let()
    {
        Assert.Equal(PlotAccessKind.Owner, PlotAccessRules.Decide(Owner, Plot(Owner, shared: false), invited: false, null, null, rankBuilds: false));
        Assert.Equal(PlotAccessKind.Invited, PlotAccessRules.Decide(Friend, Plot(null, shared: false), invited: true, null, null, rankBuilds: false));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(null, shared: true), invited: false, Guild, Guild, rankBuilds: true));
    }

    [Fact]
    public void An_invited_character_builds_whatever_their_faction()
    {
        Assert.Equal(PlotAccessKind.Invited, PlotAccessRules.Decide(Friend, Plot(Owner, shared: false), invited: true, null, OtherGuild, rankBuilds: false));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: false), invited: false, null, null, rankBuilds: false));
    }

    [Fact]
    public void A_faction_member_builds_only_on_a_shared_plot_of_their_own_faction_with_a_rank_that_holds_build()
    {
        Assert.Equal(PlotAccessKind.Faction, PlotAccessRules.Decide(Friend, Plot(Owner, shared: true), invited: false, Guild, Guild, rankBuilds: true));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: false), invited: false, Guild, Guild, rankBuilds: true));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: true), invited: false, Guild, Guild, rankBuilds: false));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: true), invited: false, Guild, OtherGuild, rankBuilds: true));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: true), invited: false, null, Guild, rankBuilds: true));
        Assert.Equal(PlotAccessKind.None, PlotAccessRules.Decide(Friend, Plot(Owner, shared: true), invited: false, Guild, null, rankBuilds: false));
    }
}
