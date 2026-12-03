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
    private static readonly AreaId Cave = OblivionAreaIds.BuildInterior(0x0001A2B3);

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
        var run = new DungeonRun(Cave);
        run.Count(Ana, 20);
        run.Count(Bob, 16);
        run.Count(Cid, 12);
        run.Count(Dee, 3);
        run.Enter(Dee, 3);

        Assert.Equal(20, run.Level);
        Assert.Equal(4, run.Characters);
        Assert.True(run.Holds(Ana));
        Assert.Equal([Dee], run.Inside);
    }

    [Fact]
    public void Who_walks_out_makes_it_no_easier_and_the_run_ends_with_the_last_one_out()
    {
        var run = new DungeonRun(Cave);
        run.Enter(Ana, 20);
        run.Enter(Bob, 5);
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
        var run = new DungeonRun(Cave);
        run.Enter(Ana, 8);
        run.Leave(Ana, true, 0, 300);
        Assert.False(run.IsOver);
        Assert.Empty(run.Expire(299_999));

        run.Enter(Ana, 8);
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
}
