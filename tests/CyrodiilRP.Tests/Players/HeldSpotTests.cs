using System.Numerics;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Players;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Tests.Players;

public sealed class HeldSpotTests
{
    private static readonly AreaId Outside = new("L_Tamriel");
    private static readonly AreaId Inside = new("L_PersistentDungeon-2F7D4");

    // What the server holds for a character without a save until its game first says where it is.
    private static readonly Vector3 Origin = Vector3.Zero;

    // Where the game put that character: cell 3,24.
    private static readonly Vector3 Start = GameSpace.ToUnreal(3.5f * GameSpace.UnitsPerCell, 24.5f * GameSpace.UnitsPerCell, 0f);

    private static readonly Vector3 PastSlack = new(HeldSpot.Slack * 2, 0f, 0f);
    private static readonly Vector3 WithinSlack = new(HeldSpot.Slack / 2, 0f, 0f);

    [Fact]
    public void A_character_first_seen_at_the_origin_stays_where_its_game_puts_it()
    {
        var spot = new HeldSpot(Outside, Origin);

        Assert.Null(spot.Check(Outside, Start));
        Assert.Null(spot.Check(Outside, Start));
        Assert.Equal(Start, spot.Check(Outside, Start + PastSlack));
    }

    [Fact]
    public void A_character_standing_still_is_put_back_once_it_moves_past_the_slack()
    {
        var spot = new HeldSpot(Outside, Start);
        Assert.Null(spot.Check(Outside, Start));

        Assert.Null(spot.Check(Outside, Start + WithinSlack));
        Assert.Equal(Start, spot.Check(Outside, Start + PastSlack));
    }

    [Fact]
    public void In_another_area_a_character_is_held_where_it_first_stands_still_there()
    {
        var spot = new HeldSpot(Outside, Start);
        Assert.Null(spot.Check(Outside, Start));

        Assert.Null(spot.Check(Inside, Origin));
        Assert.Null(spot.Check(Inside, Start));
        Assert.Null(spot.Check(Inside, Start));
        Assert.Equal(Start, spot.Check(Inside, Origin));
    }

    // The server had the save's place, 116 cm under the spawn point the game loaded the character at: put back there, it
    // fell through the ground.
    [Fact]
    public void After_a_join_the_place_the_server_had_from_before_is_never_held()
    {
        var saved = Start;
        var spawned = Start + new Vector3(0f, 0f, HeldSpot.Slack + 50f);
        var spot = HeldSpot.AfterJoin(Outside, saved);

        Assert.Null(spot.Check(Outside, saved));
        Assert.Null(spot.Check(Outside, saved));
        Assert.Null(spot.Check(Outside, spawned));
        Assert.Null(spot.Check(Outside, spawned));
        Assert.Equal(spawned, spot.Check(Outside, spawned + PastSlack));
    }

    [Fact]
    public void A_released_hold_takes_the_spot_the_character_next_stands_still_at()
    {
        var spot = new HeldSpot(Outside, Start);
        Assert.Null(spot.Check(Outside, Start));

        spot.Release();
        var walked = Start + new Vector3(0f, 10f * HeldSpot.Slack, 0f);

        Assert.Null(spot.Check(Outside, walked));
        Assert.Null(spot.Check(Outside, walked));
        Assert.Equal(walked, spot.Check(Outside, walked + PastSlack));
    }

    [Fact]
    public void Releasing_a_hold_whose_game_has_not_reported_still_waits_for_it()
    {
        var spot = HeldSpot.AfterJoin(Outside, Start);

        spot.Release();

        Assert.Null(spot.Check(Outside, Start));
        Assert.Null(spot.Check(Outside, Start));
        Assert.Null(spot.Check(Outside, Start + PastSlack));
    }
}
