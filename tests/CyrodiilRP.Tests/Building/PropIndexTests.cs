using System.Numerics;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class PropIndexTests
{
    private static PropIndex IndexOf(params PropEntry[] entries) => new(CatalogPropRegistry.Load(CatalogPropRegistryTests.FileOf(entries)).All);

    private static PropEntry Prop(string key, PropType type = PropType.Static, int placements = 1, string name = "", string[]? keywords = null,
        string description = "", float size = 30f) =>
        CatalogPropRegistryTests.Entry(key, type) with
        {
            Name = name.Length > 0 ? name : key,
            Placements = placements,
            Keywords = keywords ?? [],
            Description = description,
            Size = [size, size, size],
        };

    private static PropQuery Words(string text) => new(text, PropKind.Any, PropSize.Any, 0, []);

    private static List<string> KeysFound(PropIndex index, PropQuery query) => index.Find(query).Props.Select(p => p.Key).ToList();

    [Fact]
    public void A_word_finds_the_props_with_a_word_that_starts_so_in_their_editor_id()
    {
        var index = IndexOf(
            Prop("lamp", name: "Lamp") with { EditorId = "LightsIronLampHanging400" },
            Prop("bed", name: "Bed") with { EditorId = "LCBed03L" });

        Assert.Equal(["lamp"], KeysFound(index, Words("iron")));
        Assert.Equal(["lamp"], KeysFound(index, Words("LAM")));
        Assert.Equal(["bed"], KeysFound(index, Words("lcbed03l")));
        Assert.Empty(KeysFound(index, Words("throne")));
    }

    [Fact]
    public void Every_word_of_a_search_must_match()
    {
        var index = IndexOf(Prop("iron-lamp", name: "Iron lamp"), Prop("wooden-lamp", name: "Wooden lamp"));

        Assert.Equal(["iron-lamp"], KeysFound(index, Words("lamp, iron")));
    }

    [Fact]
    public void A_match_in_the_name_comes_before_one_in_the_keywords_and_one_in_the_description_last()
    {
        var index = IndexOf(
            Prop("told", placements: 900, description: "A stool beside a barrel."),
            Prop("tagged", placements: 500, keywords: ["barrel"]),
            Prop("named", placements: 1, name: "Barrel"));

        Assert.Equal(["named", "tagged", "told"], KeysFound(index, Words("barrel")));
    }

    [Fact]
    public void Without_words_the_props_the_game_places_most_come_first()
    {
        var index = IndexOf(Prop("rare", placements: 2), Prop("common", placements: 300), Prop("never", placements: 0));

        Assert.Equal(["common", "rare", "never"], KeysFound(index, Words("  ")));
    }

    [Fact]
    public void The_chips_keep_to_what_a_prop_is_and_how_big()
    {
        var index = IndexOf(
            Prop("chair", PropType.Furniture, size: 90f),
            Prop("chest", PropType.Container, size: 90f),
            Prop("tree", PropType.Tree, size: 900f),
            Prop("cup", size: 10f));

        Assert.Equal(["chair"], KeysFound(index, new PropQuery("", PropKind.Furniture, PropSize.Any, 0, [])));
        Assert.Equal(["tree"], KeysFound(index, new PropQuery("", PropKind.Plant, PropSize.Any, 0, [])));
        Assert.Equal(["cup"], KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Tiny, 0, [])));
        Assert.Equal(["chair", "chest"], KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Small, 0, [])).Order().ToList());
        Assert.Empty(KeysFound(index, new PropQuery("", PropKind.Door, PropSize.Any, 0, [])));
    }

    [Fact]
    public void A_tab_s_preset_keeps_to_its_types_categories_and_words_beside_the_words_typed()
    {
        var index = IndexOf(
            Prop("anvil-house", name: "Anvil house") with { Category = "architecture/anvil" },
            Prop("house-door", PropType.Door, name: "House door") with { Category = "architecture/anvil" },
            Prop("house-rug", name: "House rug") with { Category = "clutter" },
            Prop("barn", name: "Barn") with { Category = "architecture" });
        var houses = new PropPreset([], ["architecture"], "house");
        var doors = new PropPreset([PropType.Door], [], string.Empty);

        Assert.Equal(["anvil-house", "house-door"], KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Any, 0, [houses])).Order().ToList());
        Assert.Equal(["anvil-house"], KeysFound(index, new PropQuery("anvil", PropKind.Any, PropSize.Any, 0, [houses with { Types = [PropType.Static] }])));
        Assert.Equal(["house-door"], KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Any, 0, [doors])));
        Assert.Empty(KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Any, 0, [new PropPreset([], ["archi"], string.Empty)])));
        Assert.Equal(["barn", "house-rug"], KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Any, 0, [new PropPreset([], [], "barn rug")])).Order().ToList());
        Assert.Equal(["barn", "house-door"],
            KeysFound(index, new PropQuery("", PropKind.Any, PropSize.Any, 0, [doors, new PropPreset([], [], "barn")])).Order().ToList());
    }

    [Fact]
    public void A_search_answers_a_page_at_a_time()
    {
        var count = PropIndex.PageSize + 5;
        var index = IndexOf(Enumerable.Range(0, count).Select(n => Prop($"crate-{n:D3}", placements: count - n)).ToArray());

        var first = index.Find(Words("crate"));
        var second = index.Find(new PropQuery("crate", PropKind.Any, PropSize.Any, PropIndex.PageSize, []));
        var past = index.Find(new PropQuery("crate", PropKind.Any, PropSize.Any, count + 10, []));

        Assert.Equal(count, first.Total);
        Assert.Equal(PropIndex.PageSize, first.Props.Count);
        Assert.Equal("crate-000", first.Props[0].Key);
        Assert.Equal(PropIndex.PageSize, second.First);
        Assert.Equal(5, second.Props.Count);
        Assert.Equal(count, past.First);
        Assert.Empty(past.Props);
    }

    [Fact]
    public void Every_type_of_the_game_has_its_chip()
    {
        foreach (var type in Enum.GetValues<PropType>())
            Assert.NotEqual(PropKind.Any, PropIndex.KindOf(type));
    }

    [Fact]
    public void A_prop_s_size_is_its_longest_side()
    {
        Assert.Equal(PropSize.Tiny, PropIndex.SizeOf(new Vector3(49f, 10f, 10f)));
        Assert.Equal(PropSize.Small, PropIndex.SizeOf(new Vector3(10f, 50f, 10f)));
        Assert.Equal(PropSize.Medium, PropIndex.SizeOf(new Vector3(10f, 10f, 200f)));
        Assert.Equal(PropSize.Large, PropIndex.SizeOf(new Vector3(500f, 10f, 10f)));
    }

    [Fact]
    public void The_shipped_catalog_finds_a_bed_to_sleep_in_on_the_first_page()
    {
        var catalog = PropCatalog.ReadShipped();

        var found = catalog.Index.Find(new PropQuery("bed", PropKind.Furniture, PropSize.Any, 0, []));

        Assert.NotEmpty(found.Props);
        Assert.All(found.Props, prop => Assert.Equal(PropType.Furniture, prop.Type));
        Assert.Contains(found.Props, prop => prop.Piece.Object == PieceObject.Furniture);
    }
}
