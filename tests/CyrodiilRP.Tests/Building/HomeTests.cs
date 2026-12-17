using System.Numerics;
using CyrodiilRP.Common.Building;
using CyrodiilRP.Data;
using CyrodiilRP.Server;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Tests.Building;

public sealed class HomeTests
{
    [Fact]
    public void The_door_marker_is_a_mesh_nobody_bumps_into_and_a_shell_starts_with_one_where_one_arrives()
    {
        var settings = new BuildingSettings();
        var marker = Assert.Single(settings.ListPieces(), piece => piece.HomeMarker);
        Assert.Equal(BuildingSettings.HomeMarkerKey, marker.Key);
        Assert.Equal(PieceObject.Mesh, marker.Object);
        Assert.False(marker.Collides);

        var rooms = settings.HomeInteriors.Single(interior => interior.Key == settings.ShellInterior);
        var home = ShellInteriors.Of(settings.HouseShells.Single(shell => shell.Buildings.Contains("FarmHouse01")), rooms, settings);
        var start = Assert.Single(home.Starts, start => start.Piece == BuildingSettings.HomeMarkerKey);
        Assert.Equal([0f, 0f, 0f], [start.X, start.Y, start.Z]);
        Assert.Equal(home.ArrivalYaw, start.Yaw);

        var broken = new BuildingSettings();
        broken.Pieces.Add(new PieceSettings { Key = "marker.door", Name = "A door marker", Asset = "/Game/A.A", HomeMarker = true, HomeDoor = true, Object = PieceObject.Door, Form = "0x1" });
        Assert.Throws<InvalidOperationException>(broken.Check);
    }

    [Fact]
    public void An_interior_names_its_cells_as_the_platform_s_areas_and_arrives_as_the_game_s_door_puts_the_player()
    {
        var interior = new HomeInteriorSettings
        {
            Key = "rosethorn",
            Name = "Rosethorn Hall",
            Cells = ["0x00027D51", "2AD5A"],
            Door = "0x00027E16",
            X = 70f,
            Y = -140f,
            Z = 7f,
            Heading = MathF.PI / 2f,
        };

        Assert.Equal(["L_PersistentDungeon-27D51", "L_PersistentDungeon-2AD5A"], interior.ListAreas().Select(area => area.ToManaged()));
        Assert.Equal(new Vector3(100f, 200f, 10f), interior.Arrival);
        // The game's east (heading 90 degrees) is Unreal's yaw 0
        Assert.Equal(0f, interior.ArrivalYaw, 0.01f);
        Assert.Equal(0x27E16u, interior.DoorRefId);
        Assert.Equal(0u, HomeInteriorSettings.ReadCell("not hex"));
    }

    [Fact]
    public void The_shipped_interiors_and_home_doors_pass_the_settings_check_and_a_broken_one_stops_the_mod()
    {
        var settings = new BuildingSettings();
        settings.Check();
        Assert.NotEmpty(settings.HomeInteriors);
        Assert.Contains(settings.ListPieces(), piece => piece.HomeDoor && piece.Object == PieceObject.Door);

        settings.HomeInteriors.Add(new HomeInteriorSettings { Key = "broken", Name = "Broken", Cells = ["nothing"] });
        Assert.Throws<InvalidOperationException>(settings.Check);

        var twice = new BuildingSettings();
        twice.HomeInteriors.Add(new HomeInteriorSettings { Key = twice.HomeInteriors[0].Key, Name = "Again", Cells = ["0x1"] });
        Assert.Throws<InvalidOperationException>(twice.Check);

        var noRooms = new BuildingSettings { ShellInterior = "nowhere" };
        Assert.Throws<InvalidOperationException>(noRooms.Check);

        var doors = new BuildingSettings();
        doors.Pieces.Add(new PieceSettings { Key = "mesh.home", Name = "A mesh", Asset = "/Game/A.A", HomeDoor = true });
        Assert.Throws<InvalidOperationException>(doors.Check);
    }

    [Fact]
    public void The_interiors_to_choose_from_leave_out_houses_with_people_and_the_buildings_have_their_shells()
    {
        var interiors = ShippedHomeInteriors.All();
        Assert.DoesNotContain(interiors, interior => interior.Key is "rosethorn" or "empty");
        Assert.Equal(["L_PersistentDungeon-2F7D4"], Assert.Single(interiors, interior => interior.Key == "aleswell").ListAreas().Select(area => area.ToManaged()));

        var shells = ShippedHouseShells.All();
        Assert.True(shells.Count > 100);
        Assert.All(shells, shell => Assert.NotEmpty(shell.Pieces));
        var farmhouse = Assert.Single(shells, shell => shell.Buildings.Contains("FarmHouse01"));
        Assert.Equal(["prop.farmhouseinterior01", "prop.farmhouse01interiorwalls"], farmhouse.Pieces.Select(piece => piece.Piece));
        Assert.True(new BuildingSettings().ListPieces().Single(piece => piece.Key == farmhouse.Doors[0].Door.Piece).HomeDoor);
    }

    [Fact]
    public void A_shell_stands_far_off_the_shell_interior_s_own_rooms_with_its_door_a_light_and_a_hold()
    {
        var settings = new BuildingSettings();
        var rooms = settings.HomeInteriors.Single(interior => interior.Key == settings.ShellInterior);
        var shell = settings.HouseShells.Single(each => each.Buildings.Contains("FarmHouse01"));

        var home = ShellInteriors.Of(shell, rooms, settings);
        Assert.Equal("shell-farmhouse01", home.Key);
        Assert.True(ShellInteriors.IsShell(home.Key));
        Assert.Equal(rooms.ListAreas(), home.ListAreas());
        Assert.Equal(rooms.X + settings.ShellAwayX, home.X);
        Assert.Equal(0u, home.DoorRefId);
        Assert.Equal(settings.ShellHoldSeconds, home.HoldSeconds);
        Assert.Equal([.. shell.Pieces.Select(piece => piece.Piece), shell.Doors[0].Door.Piece, BuildingSettings.HomeMarkerKey], home.Starts.Select(start => start.Piece));
        Assert.Contains(settings.HouseShells, each => each.Buildings.Contains(settings.ShellFallback));
        Assert.Contains(settings.HouseShells, each => each.Buildings.Contains("AnvilLCHouse01"));

        var start = new PlotObjectRecord(1, 2, "prop.farmhouseinterior01", Vector3.Zero, Vector3.Zero, PlotObjectState.Built, 0, true, HomeStartRefs.Shell, MaterialBill.Empty);
        Assert.True(HomeStartRefs.IsStart(start));
        Assert.True(HomeStartRefs.IsStart(start with { PlacedByRef = HomeStartRefs.Start }));
        Assert.False(HomeStartRefs.IsStart(start with { PlacedByRef = "account:someone" }));

        var noFallback = new BuildingSettings { ShellFallback = "NoSuchHouse" };
        Assert.Throws<InvalidOperationException>(noFallback.Check);
        Assert.False(ShellInteriors.IsShell("bruma"));
    }

    [Fact]
    public void A_home_door_leads_inside_the_nearest_building_that_has_an_inside()
    {
        var farm = new HouseShellSettings { Name = "Farm", Buildings = ["FarmHouse02"] };
        var shack = new HouseShellSettings { Name = "Shack", Buildings = ["HouseLower01"] };
        HomeBuilding[] buildings =
        [
            new("FarmHouse02", new Vector3(2000f, 0f, 0f), 0f),
            new("houselower01", new Vector3(500f, 0f, 0f), 0f),
            new("RockGreatForest01", new Vector3(10f, 0f, 0f), 0f),
        ];

        Assert.Same(shack, HomeInteriorRules.Nearest(Vector3.Zero, buildings, [farm, shack]));
        Assert.Same(farm, HomeInteriorRules.Nearest(new Vector3(1900f, 0f, 0f), buildings, [farm, shack]));
        Assert.Null(HomeInteriorRules.Nearest(Vector3.Zero, [buildings[2]], [farm, shack]));

        var drawer = new Piece("house.farmhouse-2", "Farmhouse, long", PieceCategory.Houses, "/Game/Forms/worldobjects/static/FarmHouse02.FarmHouse02", 1f,
            PieceUse.Residential, PieceObject.Mesh, 0, null, string.Empty, true, null, HomeDoor: false, HomeMarker: false);
        Assert.Equal("FarmHouse02", HomeInteriorRules.BuildingOf(drawer, catalog: null));
        Assert.Null(HomeInteriorRules.BuildingOf(drawer with { Asset = "/Game/Art/Environment/SM_wall.SM_wall" }, catalog: null));
        Assert.Null(HomeInteriorRules.BuildingOf(drawer with { Key = PropKeys.Of("farmhouse02") }, catalog: null));
    }

    [Fact]
    public void A_shell_with_two_doorways_has_a_door_and_a_marker_in_each_and_is_entered_by_the_side_of_the_house()
    {
        var settings = new BuildingSettings();
        var rooms = settings.HomeInteriors.Single(interior => interior.Key == settings.ShellInterior);
        var shell = settings.HouseShells.Single(each => each.Buildings.Contains("HouseLower02"));
        Assert.Equal(2, shell.Doors.Count);
        Assert.All(shell.Doors, door => Assert.True(door.HasOutside));

        var home = ShellInteriors.Of(shell, rooms, settings);
        Assert.Equal(shell.Doors, home.Ways);
        Assert.Equal(2, home.Starts.Count(start => start.Piece == BuildingSettings.HomeMarkerKey));
        Assert.Equal(shell.Doors.Select(door => door.Door), home.Starts.Where(start => start.Piece == shell.Doors[0].Door.Piece));

        // The house turned a quarter round and moved: a door by either doorway outside picks that one inside
        var house = new HomeBuilding("HouseLower02", new Vector3(1000f, 500f, 0f), 90f);
        foreach (var index in new[] { 0, 1 })
        {
            var outside = new Vector2(shell.Doors[index].OutsideX, shell.Doors[index].OutsideY);
            var door = new Vector3(house.Position.X - outside.Y, house.Position.Y + outside.X, 0f);
            Assert.Equal(index, HomeInteriorRules.WayFor(door, house, shell.Doors));
        }

        HouseShellDoorSettings[] unknown = [new(), new()];
        Assert.Equal(0, HomeInteriorRules.WayFor(Vector3.Zero, house, unknown));
    }

    [Fact]
    public void A_home_is_in_no_area_s_list_of_plots_and_is_found_by_its_plot_outside()
    {
        var registry = new PlotRegistry();
        var outside = Plot(1, "L_Tamriel", homeOf: null);
        var home = Plot(2, "L_PersistentDungeon-302EA", homeOf: 1) with { OwnerCharacterId = 7 };
        registry.Add(outside with { OwnerCharacterId = 7 });
        registry.Add(home);

        Assert.Equal([1L], registry.All.Select(plot => plot.Id));
        Assert.Empty(registry.ListIn(home.AreaId));
        Assert.Null(registry.FindAt(home.AreaId, 0f, 0f));
        Assert.Equal(1, registry.CountOwnedBy(7));
        Assert.Equal(2, registry.FindHomeOf(1)?.Id);
        Assert.Null(registry.FindHomeOf(2));
        Assert.True(registry.TryFind(2, out var found) && found.IsHome);
    }

    private static PlotRecord Plot(long id, string area, long? homeOf) =>
        new(id, area, new PlotBox(0, 0, homeOf is null ? 4 : 0, homeOf is null ? 4 : 0, 0f, 1500f), PlotKind.Residential, 0, 0, null, Vector3.Zero, 0f,
            SharedWithFaction: false, ForSale: false, HomeOf: homeOf, Interior: homeOf is null ? null : "bruma");
}
