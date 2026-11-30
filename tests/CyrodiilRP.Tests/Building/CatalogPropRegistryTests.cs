using System.Text.Json;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class CatalogPropRegistryTests
{
    private const string BaseGame = "Oblivion.esm";
    private const string Expansion = "Knights.esp";

    internal static PropEntry Entry(string key, PropType type, string plugin = BaseGame, int? contents = null, string? editorId = null) =>
        new(key, editorId ?? key, key, "0002E92F", plugin, type, $"/Game/Forms/worldobjects/static/{key}.{key}", "clutter", [10f, 20f, 30f], 1,
            $"images/thumbs/{key}.webp", [], string.Empty, type == PropType.Container ? contents ?? 0 : contents, string.Empty);

    internal static string FileOf(params PropEntry[] entries) =>
        JsonSerializer.Serialize(new PropFile("1", "2026-11-27T13:31:14Z", [.. entries]), PropJson.Default.PropFile);

    [Fact]
    public void The_shipped_props_load_as_pieces_of_their_own_category_under_keys_a_plot_keeps()
    {
        var registry = CatalogPropRegistry.LoadShipped();

        Assert.True(registry.All.Count > 8_000, $"{registry.All.Count} props");
        Assert.All(registry.All, prop =>
        {
            Assert.Equal(PropKeys.Of(prop.Key), prop.Piece.Key);
            Assert.True(prop.Piece.Key.Length <= PlotBook.MostPieceLength, prop.Piece.Key);
            Assert.Equal(PieceCategory.Props, prop.Piece.Category);
            Assert.Equal(PieceUse.Any, prop.Piece.Use);
            Assert.Equal(prop.Piece.Object == PieceObject.Mesh, prop.Piece.FormId == 0u);
            Assert.StartsWith("/Game/", prop.Piece.Asset);
        });
        Assert.Contains(registry.All, prop => prop.Piece.Object == PieceObject.Furniture);
        Assert.Contains(registry.All, prop => prop.Piece.Object == PieceObject.Container);
        Assert.Contains(registry.All, prop => prop.Piece.Object == PieceObject.Door);
    }

    [Fact]
    public void The_shipped_lights_stand_as_their_light_form_whose_blueprint_shines()
    {
        var registry = CatalogPropRegistry.LoadShipped();

        Assert.All(registry.All.Where(prop => prop.Type == PropType.Light), light =>
            Assert.StartsWith("/Game/Forms/worldobjects/light/", light.Piece.Asset));
        Assert.True(registry.TryFind("cathedralcryptlight01grey128", out var crypt));
        Assert.Equal("/Game/Forms/worldobjects/light/CathedralCryptLight01Grey128.CathedralCryptLight01Grey128", crypt.Piece.Asset);
    }

    [Fact]
    public void Only_the_base_game_s_furniture_empty_containers_and_animated_doors_become_the_game_s_objects()
    {
        Assert.Equal(PieceObject.Furniture, CatalogPropRegistry.ObjectOf(Entry("bed", PropType.Furniture)));
        Assert.Equal(PieceObject.Container, CatalogPropRegistry.ObjectOf(Entry("chest", PropType.Container, contents: 0)));
        Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("loot", PropType.Container, contents: 3)));
        Assert.Equal(PieceObject.Door, CatalogPropRegistry.ObjectOf(Entry("door", PropType.Door, editorId: "AnvilDoorMCAnim01")));
        Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("load-door", PropType.Door, editorId: "ChorrolLoadDoor01")));
        Assert.Equal(PieceObject.Mesh,
            CatalogPropRegistry.ObjectOf(Entry("cell", PropType.Door, editorId: "ICPrisonDoorAnim") with { Script = "PrisonCellDoorScript" }));
        Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("throne", PropType.Furniture) with { Script = "ThroneScript" }));
        Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("knight-bed", PropType.Furniture, Expansion)));
        Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("knight-chest", PropType.Container, Expansion, contents: 0)));
        foreach (var type in new[] { PropType.Static, PropType.Activator, PropType.Light, PropType.Flora, PropType.Tree })
            Assert.Equal(PieceObject.Mesh, CatalogPropRegistry.ObjectOf(Entry("mesh", type)));
    }

    [Fact]
    public void The_game_s_plants_are_walked_through_and_everything_else_blocks_the_way()
    {
        foreach (var type in Enum.GetValues<PropType>())
            Assert.Equal(type != PropType.Flora, CatalogPropRegistry.CollidesOf(type));

        var registry = CatalogPropRegistry.Load(FileOf(Entry("potato", PropType.Flora), Entry("crate", PropType.Static)));
        Assert.True(registry.TryFind("potato", out var potato));
        Assert.False(potato.Piece.Collides);
        Assert.True(registry.TryFind("crate", out var crate));
        Assert.True(crate.Piece.Collides);
    }

    [Fact]
    public void A_mesh_keeps_no_form_and_the_game_s_object_keeps_its_own()
    {
        var registry = CatalogPropRegistry.Load(FileOf(Entry("bed", PropType.Furniture), Entry("crate", PropType.Static)));

        Assert.True(registry.TryFind("bed", out var bed));
        Assert.Equal(0x0002E92Fu, bed.Piece.FormId);
        Assert.True(registry.TryFind("crate", out var crate));
        Assert.Equal(0u, crate.Piece.FormId);
    }

    [Fact]
    public void A_broken_file_stops_the_load()
    {
        Assert.Throws<InvalidOperationException>(() => CatalogPropRegistry.Load(FileOf(Entry("crate", PropType.Static), Entry("crate", PropType.Static))));
        Assert.Throws<InvalidOperationException>(() => CatalogPropRegistry.Load(FileOf(Entry("crate", PropType.Static, contents: 1))));
        Assert.Throws<InvalidOperationException>(() => CatalogPropRegistry.Load(FileOf(Entry("crate", PropType.Static) with { Size = [1f, 2f] })));
        Assert.Throws<InvalidOperationException>(() => CatalogPropRegistry.Load(FileOf(Entry("crate", PropType.Static) with { Form = "nope" })));
        Assert.Throws<InvalidOperationException>(() =>
            CatalogPropRegistry.Load(FileOf(Entry(new string('k', PlotBook.MostPieceLength), PropType.Static))));
    }
}
