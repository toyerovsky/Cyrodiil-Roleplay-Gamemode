using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class FurnitureMarkerTests
{
    private const float Close = 0.01f;

    [Fact]
    public void A_marker_turns_with_its_furniture_round_the_furniture_and_faces_the_furniture_yaw_and_its_own()
    {
        var marker = new FurnitureMarker(new Vector3(100f, 0f, -40f), 90f, 2);

        Assert.Equal(new Vector3(1100f, 500f, 60f), marker.PositionAt(new Vector3(1000f, 500f, 100f), 0f));
        var turned = marker.PositionAt(new Vector3(1000f, 500f, 100f), 90f);
        Assert.InRange(turned.X, 1000f - Close, 1000f + Close);
        Assert.InRange(turned.Y, 600f - Close, 600f + Close);
        Assert.Equal(180f, marker.YawAt(90f));
    }

    [Fact]
    public void Each_kind_the_game_has_names_its_marker_mesh_and_another_is_refused()
    {
        Assert.Equal("/Game/ArtOriginal/meshes/SM_furnituremarker02_editormarker.SM_furnituremarker02_editormarker", FurnitureMarker.AssetOf(2));
        Assert.Equal("/Game/ArtOriginal/meshes/SM_furnituremarker14_editormarker.SM_furnituremarker14_editormarker", FurnitureMarker.AssetOf(14));
        Assert.Throws<ArgumentOutOfRangeException>(() => FurnitureMarker.AssetOf(5));
    }

    [Fact]
    public void The_shipped_table_holds_the_catalogues_beds_with_the_side_the_game_uses()
    {
        var bed = FurnitureMarkerTable.Of(0x0002F3F3);
        var marker = Assert.Single(bed);
        Assert.Equal(2, marker.Kind);
        Assert.True(marker.Offset.X > 100f);
        Assert.Equal(2, FurnitureMarkerTable.Of(0x0002ED01).Count);
        Assert.Empty(FurnitureMarkerTable.Of(0x00000001));
    }

    [Fact]
    public void Every_furniture_piece_of_the_drawer_that_docks_a_character_has_its_markers()
    {
        var furniture = new PieceRegistry(new BuildingSettings().ListPieces()).All.Where(piece => piece.Object == PieceObject.Furniture).ToList();

        Assert.NotEmpty(furniture);
        Assert.All(furniture, piece => Assert.NotEmpty(FurnitureMarkerTable.Of(piece.FormId)));
    }
}
