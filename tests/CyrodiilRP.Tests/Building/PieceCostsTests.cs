using System.Text.Json;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PieceCostsTests
{
    private static readonly BuildingSettings Settings = new();
    private static readonly PieceRegistry Pieces = new(Settings.ListPieces());

    [Fact]
    public void The_shipped_rules_are_valid_and_every_piece_but_a_door_marker_costs_something()
    {
        Settings.Check();

        Assert.All(Pieces.All, piece => Assert.Equal(piece.HomeMarker, CostOf(piece.Key, size: null).IsEmpty));
    }

    [Fact]
    public void A_chest_a_bed_and_a_fireplace_cost_what_the_team_asked()
    {
        Assert.Equal("iron:1,plank:2", CostOf("furniture.chest", size: null).Format());
        Assert.Equal("stone:5", CostOf("furniture.fireplace", size: null).Format());
        Assert.Equal("plank:2", CostOf("furniture.bed", size: null).Format());
    }

    [Fact]
    public void A_catalog_prop_with_no_rule_of_its_own_costs_by_its_size()
    {
        var prop = Pieces.All.First(piece => piece.Category == PieceCategory.Decoration && piece.Object == PieceObject.Mesh);

        Assert.Equal("plank:6,stone:2", CostOf(prop.Key, PropSize.Large).Format());
        Assert.Equal("plank:3", CostOf(prop.Key, PropSize.Medium).Format());
        Assert.Equal("plank:1", CostOf(prop.Key, PropSize.Small).Format());
    }

    [Fact]
    public void A_rule_matches_a_key_by_its_start_and_a_name_by_a_whole_word()
    {
        var rules = new List<CostRuleSettings>
        {
            new() { Pieces = ["house.tent-*"], Cost = new() { ["plank"] = 4 } },
            new() { Words = ["fire"], Cost = new() { ["stone"] = 1 } },
        };

        var tent = Pieces.All.First(piece => piece.Key.StartsWith("house.tent-", StringComparison.Ordinal));
        Assert.Equal("plank:4", PieceCosts.CostOf(tent, size: null, rules).Format());
        Assert.True(PieceCosts.CostOf(Pieces.All.First(piece => piece.Key == "furniture.fireplace"), size: null, rules).IsEmpty);
    }

    [Fact]
    public void A_server_owner_names_a_rules_category_kind_and_size_by_name()
    {
        var rule = JsonSerializer.Deserialize<CostRuleSettings>(
            """{ "Category": "Houses", "Object": "Door", "Size": "Large", "Cost": { "plank": 2 } }""")!;

        Assert.Equal(PieceCategory.Houses, rule.Category);
        Assert.Equal(PieceObject.Door, rule.Object);
        Assert.Equal(PropSize.Large, rule.Size);
        Assert.Null(JsonSerializer.Deserialize<CostRuleSettings>("{}")!.Size);
    }

    private static MaterialBill CostOf(string key, PropSize? size)
    {
        Assert.True(Pieces.TryFind(key, out var piece), key);
        return PieceCosts.CostOf(piece, size, Settings.CostRules);
    }
}
