using System.Numerics;
using CyrodiilRP.Server.Building;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Tests.Building;

public sealed class HomeRulesTests
{
    private const long Now = 100_000;

    [Fact]
    public void A_character_on_the_way_in_or_out_takes_no_harm()
    {
        Assert.True(HomeRules.Spares(Trip(HomeTripStage.Entering), isHeld: false, Now));
        Assert.True(HomeRules.Spares(Trip(HomeTripStage.Leaving), isHeld: false, Now));
    }

    [Fact]
    public void Inside_a_character_is_spared_while_held_and_for_the_grace_after_and_no_longer()
    {
        var inside = Trip(HomeTripStage.Inside) with { SparedUntilMs = Now + HomeRules.LandingGraceMs };

        Assert.True(HomeRules.Spares(inside with { SparedUntilMs = 0 }, isHeld: true, Now));
        Assert.True(HomeRules.Spares(inside, isHeld: false, Now + HomeRules.LandingGraceMs - 1));
        Assert.False(HomeRules.Spares(inside, isHeld: false, Now + HomeRules.LandingGraceMs));
    }

    [Fact]
    public void Only_a_character_ten_metres_under_the_arrival_spot_and_near_it_across_has_fallen_through()
    {
        var arrival = new Vector3(46000f, -2260f, 10234f);

        Assert.False(HomeRules.HasFallen(arrival - new Vector3(0f, 0f, HomeRules.FallenDepth - 1f), arrival));
        Assert.True(HomeRules.HasFallen(arrival - new Vector3(300f, 0f, HomeRules.FallenDepth + 1f), arrival));
        Assert.False(HomeRules.HasFallen(new Vector3(17088f, -145921f, 0f), arrival));
    }

    [Fact]
    public void One_comes_out_a_step_further_from_the_door_than_they_stood_and_lifted()
    {
        var stood = new HomeSpot(new Vector3(1000f, 500f, 200f), 90f);

        var away = HomeRules.StepAway(stood, door: new Vector3(1000f, 400f, 180f));
        Assert.Equal(new Vector3(1000f, 500f + HomeRules.StepFromDoor, 200f + HomeRules.ArrivalLift), away.Position);
        Assert.Equal(90f, away.Yaw);

        var onTheDoor = HomeRules.StepAway(stood, door: stood.Position);
        Assert.Equal(stood.Position + new Vector3(0f, 0f, HomeRules.ArrivalLift), onTheDoor.Position);
    }

    private static HomeTrip Trip(HomeTripStage stage) => new(1, default(DimensionId), new HashSet<AreaId>(), stage, 2, Now, Return: null);
}
