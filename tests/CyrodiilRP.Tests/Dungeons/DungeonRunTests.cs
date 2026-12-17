using CyrodiilRP.Server;
using CyrodiilRP.Server.Dungeons;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;

namespace CyrodiilRP.Tests.Dungeons;

public sealed class DungeonRunTests
{
    private static readonly Guid Ana = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Bob = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Cid = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Dee = Guid.Parse("00000000-0000-0000-0000-000000000004");
    private static readonly Guid Eve = Guid.Parse("00000000-0000-0000-0000-000000000005");
    private static readonly AreaId Cave = OblivionAreaIds.BuildInterior(0x0001A2B3);
    private static readonly AreaId Depths = OblivionAreaIds.BuildInterior(0x0001A2B4);
    private static readonly AreaId Vault = OblivionAreaIds.BuildInterior(0x0001A2B5);
    private static readonly DimensionId CaveCopy = new(7);
    private static readonly DimensionId DepthsCopy = new(8);
    private static readonly DimensionId VaultCopy = new(9);

    [Fact]
    public void Health_grows_with_every_character_and_damage_stops_at_the_most()
    {
        var settings = new DungeonSettings();
        Assert.Equal(1.5, DungeonRules.Health(1, settings));
        Assert.Equal(6, DungeonRules.Health(4, settings));
        Assert.Equal(1.5, DungeonRules.Damage(1, settings));
        Assert.Equal(2.5, DungeonRules.Damage(2, settings));
        Assert.Equal(2.5, DungeonRules.Damage(4, settings));
    }

    [Fact]
    public void A_creature_hits_harder_and_a_player_hits_a_tougher_creature()
    {
        var settings = new DungeonSettings();
        Assert.Equal(-15f, DungeonRules.Strength(-10, true, 1, settings));
        Assert.Equal(-25f, DungeonRules.Strength(-10, true, 4, settings));
        Assert.Equal(-10f, DungeonRules.Strength(-60, false, 4, settings));
        Assert.Equal(5f, DungeonRules.Strength(5, true, 4, settings));
    }

    [Fact]
    public void The_run_is_as_high_as_its_highest_character_and_as_big_as_the_party_that_started_it()
    {
        var run = new DungeonRun(DungeonRunKind.Party, Cave, CaveCopy);
        run.Count(Ana, 20);
        run.Count(Bob, 16);
        run.Count(Cid, 12);
        run.Count(Dee, 3);
        run.Enter(Dee, 3, CaveCopy);

        Assert.Equal(20, run.Level);
        Assert.Equal(4, run.Characters);
        Assert.True(run.Holds(Ana));
        Assert.Equal([Dee], run.Inside);
    }

    [Fact]
    public void Who_walks_out_makes_it_no_easier_and_the_run_ends_with_the_last_one_out()
    {
        var run = new DungeonRun(DungeonRunKind.Party, Cave, CaveCopy);
        run.Enter(Ana, 20, CaveCopy);
        run.Enter(Bob, 5, CaveCopy);
        run.Leave(Ana, false, 1_000, 300);

        Assert.Equal(20, run.Level);
        Assert.Equal(2, run.Characters);
        Assert.False(run.IsOver);

        run.Leave(Bob, false, 2_000, 300);
        Assert.True(run.IsOver);
    }

    [Fact]
    public void A_character_that_dropped_or_died_is_awaited_for_the_grace_time_only()
    {
        var run = new DungeonRun(DungeonRunKind.Party, Cave, CaveCopy);
        run.Enter(Ana, 8, CaveCopy);
        run.Leave(Ana, true, 0, 300);
        Assert.False(run.IsOver);
        Assert.Empty(run.Expire(299_999));

        run.Enter(Ana, 8, CaveCopy);
        run.Leave(Ana, true, 400_000, 300);
        Assert.Equal([Ana], run.Expire(700_000));
        Assert.True(run.IsOver);
    }

    [Fact]
    public void Only_interiors_are_dungeons_and_the_settings_are_checked()
    {
        Assert.True(DungeonRules.IsInterior(Cave));
        Assert.False(DungeonRules.IsInterior(OblivionAreaIds.BuildExterior("Tamriel")));
        Assert.True(new DungeonSettings { Exclude = ["0001A2B3"] }.Excludes(0x0001A2B3));
        Assert.False(DungeonRules.Zone.RemoveWeak);
        Assert.Throws<InvalidOperationException>(() => new DungeonSettings { MostDamage = 0 }.RequireValid());
        Assert.Throws<InvalidOperationException>(() => new DungeonSettings { GraceSeconds = -1 }.RequireValid());
        Assert.Throws<InvalidOperationException>(() => new DungeonSettings { Exclude = ["cave"] }.RequireValid());
    }

    [Fact]
    public void A_run_holds_each_level_it_went_down_to_and_gives_them_back_deepest_first()
    {
        var run = new DungeonRun(DungeonRunKind.Party, Cave, CaveCopy);
        run.AddLevel(Depths, DepthsCopy);
        run.AddLevel(Vault, VaultCopy);

        Assert.Equal(new FullAreaId(CaveCopy, Cave), run.EntranceArea);
        Assert.Equal(DepthsCopy, run.DimensionOf(Depths));
        Assert.Null(run.DimensionOf(OblivionAreaIds.BuildInterior(0x0001A2B6)));
        Assert.True(run.Covers(VaultCopy));
        Assert.False(run.Covers(DimensionId.Main));
        Assert.Equal([VaultCopy, DepthsCopy, CaveCopy], run.Dimensions);
    }

    [Fact]
    public void A_run_waits_for_a_character_still_loading_in_and_is_over_once_they_are_too_late()
    {
        var run = new DungeonRun(DungeonRunKind.Shared, Cave, CaveCopy);
        run.Await(Ana, 60_000, CaveCopy);
        Assert.False(run.IsOver);

        Assert.Empty(run.Expire(59_999));
        Assert.Equal([Ana], run.Expire(60_000));
        Assert.True(run.IsOver);
    }

    [Fact]
    public void One_coming_in_joins_the_run_of_their_party_else_alone_the_shared_one_and_a_new_party_none()
    {
        var runs = new DungeonRunRegistry();
        var party = runs.Begin(DungeonRunKind.Party, Cave, CaveCopy);
        party.Count(Ana, 10);
        party.Count(Bob, 12);
        var shared = runs.Begin(DungeonRunKind.Shared, Cave, DepthsCopy);
        shared.Enter(Cid, 5, DepthsCopy);

        Assert.Same(party, runs.FindEntry(Cave, [Bob], alone: true));
        Assert.Same(party, runs.FindEntry(Cave, [Ana, Dee], alone: false));
        Assert.Same(shared, runs.FindEntry(Cave, [Dee], alone: true));
        Assert.Null(runs.FindEntry(Cave, [Dee, Eve], alone: false));
        Assert.Null(runs.FindEntry(Depths, [Dee], alone: true));
        Assert.Same(party, runs.Find(CaveCopy));
        Assert.Null(runs.Find(DimensionId.Main));
    }

    [Fact]
    public void A_run_is_under_way_once_someone_stands_in_it_and_one_moving_between_levels_is_awaited_until_seen()
    {
        var run = new DungeonRun(DungeonRunKind.Party, Cave, CaveCopy);
        run.Count(Ana, 10);
        Assert.False(run.IsUnderWay);

        run.Enter(Ana, 10, CaveCopy);
        Assert.True(run.IsUnderWay);

        run.Await(Ana, 60_000, DepthsCopy);
        Assert.True(run.IsAwaited(Ana));
        Assert.Contains(Ana, run.Inside);

        run.Enter(Ana, 10, CaveCopy);
        Assert.True(run.IsAwaited(Ana));

        run.Enter(Ana, 10, DepthsCopy);
        Assert.False(run.IsAwaited(Ana));
    }
}
