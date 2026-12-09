using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Movement;
using ReadyM.Relay.Common.Oblivion;

namespace CyrodiilRP.Tests.Movement;

public sealed class MoveRulesTests
{
    private const float Cell = GameSpace.UnitsPerCell;
    private const float Middle = Cell / 2f;
    private const uint SewersInterior = 0x0001A4A3;

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(Cell, 0f)]
    [InlineData(-Cell, Cell)]
    [InlineData(Cell, -Cell)]
    public void A_spot_in_the_same_or_a_neighbouring_cell_is_within_the_loaded_ones(float acrossX, float acrossY)
    {
        var from = GameSpace.ToUnreal(Middle, Middle, 0f);
        var to = GameSpace.ToUnreal(Middle + acrossX, Middle + acrossY, 0f);

        Assert.True(MoveRules.IsWithinLoaded(GameSpace.Outside, from, GameSpace.Outside, to));
    }

    [Theory]
    [InlineData(2f * Cell, 0f)]
    [InlineData(0f, -2f * Cell)]
    [InlineData(40f * Cell, 12f * Cell)]
    public void A_spot_two_cells_away_or_more_is_past_them(float acrossX, float acrossY)
    {
        var from = GameSpace.ToUnreal(Middle, Middle, 0f);
        var to = GameSpace.ToUnreal(Middle + acrossX, Middle + acrossY, 0f);

        Assert.False(MoveRules.IsWithinLoaded(GameSpace.Outside, from, GameSpace.Outside, to));
    }

    [Fact]
    public void Another_area_is_never_within_them()
    {
        var spot = GameSpace.ToUnreal(Middle, Middle, 0f);

        Assert.False(MoveRules.IsWithinLoaded(GameSpace.Outside, spot, OblivionAreaIds.BuildInterior(SewersInterior), spot));
    }

    [Fact]
    public void Anywhere_in_the_same_interior_is_within_them()
    {
        var interior = OblivionAreaIds.BuildInterior(SewersInterior);

        Assert.True(MoveRules.IsWithinLoaded(interior, GameSpace.ToUnreal(0f, 0f, 0f), interior, GameSpace.ToUnreal(3f * Cell, 3f * Cell, 0f)));
    }
}
