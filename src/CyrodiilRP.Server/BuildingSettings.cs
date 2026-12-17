using CyrodiilRP.Common.Building;
using CyrodiilRP.Data.Building;
using CyrodiilRP.Server.Building;

namespace CyrodiilRP.Server;

internal sealed class BuildingSettings
{
    public const string HomeMarkerKey = "marker.home";
    private const string Plank = "plank";
    private const string Stone = "stone";
    private const string Iron = "iron";
    private const string Static = "static";
    private const string FurnitureFolder = "furniture";
    private const string ContainerFolder = "container";
    private const string DoorFolder = "door";
    private const string LightFolder = "light";
    private const string ImperialBanner = "/Game/Art/Environment/Architecture/imperialcity/SM_icbanner01.SM_icbanner01";
    private const string EnvironmentEffects = "/Game/Art/FX/Environment/";

    // The longest a home holds whoever comes in still, in seconds.
    private const int MostHoldSeconds = 60;

    // The farthest a piece's own light reaches, in centimetres.
    private const float MostLightReach = 5000f;

    // The longest side of a plot, in tiles of the building grid (BuildingGrid.TileCentimetres, 1.83 m).
    public int MostTiles { get; set; } = 64;

    // How high a piece may reach above a new plot's ground, in centimetres, until the staff set another.
    public float PlotHeight { get; set; } = 1500f;

    public int PlotPrice { get; set; } = 5000;

    public int PlotWeeklyTax { get; set; } = 100;

    // How many plots a character may own at once.
    public int PlotsPerCharacter { get; set; } = 1;

    // How far from a plot's edge a player's game stands its pieces, in metres. A plot farther off costs that player
    // nothing: it is not sent, and the pieces of one walked away from come down a tenth farther than this.
    public int ShowPiecesWithinMetres { get; set; } = 600;

    // The most pieces on every plot of the server together: past it nobody places more, the staff neither, as the
    // server and every game near pays for each. A house of the catalog is one piece, however many meshes it stands as.
    public int MostPiecesOnServer { get; set; } = 5000;

    // The most pieces a player's plot holds. The staff on duty build past it.
    public int MostPiecesOnPlayerPlot { get; set; } = 100;

    // The most characters an owner lets build on a plot with them.
    public int MostBuildersOnPlot { get; set; } = 20;

    // The mesh a plot's sign stands as: the game's own for-sale sign (form SignForSale01). The mesh, not the form: the
    // form comes with a skeletal mesh of it too (SK_signforsale01), and props stand only static meshes.
    public string SignAsset { get; set; } = "/Game/Art/Environment/Architecture/chorrol/SM_signforsale01.SM_signforsale01";

    // The catalogue of the architect's drawer. A server that lists its own replaces this one whole.
    public List<PieceSettings> Pieces { get; set; } =
    [
        Piece("house.farmhouse-1", "Farmhouse", PieceCategory.Houses, "FarmHouse01", PieceUse.Residential),
        Piece("house.farmhouse-2", "Farmhouse, long", PieceCategory.Houses, "FarmHouse02", PieceUse.Residential),
        Piece("house.farmhouse-3", "Farmhouse, two floors", PieceCategory.Houses, "Farmhouse03", PieceUse.Residential),
        Piece("house.lower-1", "Town house", PieceCategory.Houses, "HouseLower01", PieceUse.Residential),
        Piece("house.lower-2", "Town house, narrow", PieceCategory.Houses, "HouseLower02", PieceUse.Residential),
        Piece("house.tent-1", "Tent", PieceCategory.Houses, "Tent01", PieceUse.Any),
        Piece("house.tent-2", "Tent, large", PieceCategory.Houses, "Tent02", PieceUse.Any),
        Piece("house.tent-3", "Tent, open", PieceCategory.Houses, "Tent03", PieceUse.Any),
        Piece("house.lower-3", "Town house, wide", PieceCategory.Houses, "HouseLower03", PieceUse.Residential),
        Piece("house.anvil-lower-1", "Coastal cottage", PieceCategory.Houses, "AnvilLCHouse01", PieceUse.Residential),
        Piece("house.anvil-lower-2", "Coastal cottage, long", PieceCategory.Houses, "AnvilLCHouse02", PieceUse.Residential),
        Piece("house.anvil-middle-1", "Coastal town house", PieceCategory.Houses, "AnvilHouseMC01", PieceUse.Residential),
        Piece("house.frame-1", "House frame", PieceCategory.Houses, "FarmHouseConstruction01", PieceUse.Any),
        Piece("house.frame-3", "House frame, roofed", PieceCategory.Houses, "FarmHouseConstruction03", PieceUse.Any),
        Piece("house.inn", "Inn", PieceCategory.Houses, "AnvilLCTavern01", PieceUse.Industrial),
        Piece("floor.brick-large", "Brick floor, large", PieceCategory.Floors, "IDFloor4WayNoCol01A", PieceUse.Any),
        Piece("floor.boardwalk", "Boardwalk", PieceCategory.Floors, "AnvilBoardwalk01", PieceUse.Any),
        Piece("floor.boardwalk-corner", "Boardwalk corner", PieceCategory.Floors, "AnvilBoardwalkCorner01", PieceUse.Any),
        Piece("floor.boardwalk-end", "Boardwalk end", PieceCategory.Floors, "AnvilBoardwalkEnd02", PieceUse.Any),
        Piece("floor.boardwalk-steps", "Boardwalk steps", PieceCategory.Floors, "AnvilBoardwalkStair01", PieceUse.Any),
        Piece("farm.stable", "Stable", PieceCategory.Farm, "FarmStable01", PieceUse.Industrial),
        Piece("farm.stable-town", "Town stable", PieceCategory.Farm, "LowerClassStable01", PieceUse.Industrial),
        Piece("farm.hay", "Hay bale", PieceCategory.Farm, "HayBail01", PieceUse.Any),
        Piece("farm.trough", "Trough", PieceCategory.Farm, "Trough01", PieceUse.Any),
        Piece("farm.well", "Well", PieceCategory.Farm, "CheydinhalWell01", PieceUse.Any),
        Piece("farm.forge", "Forge", PieceCategory.Farm, "Forge01", PieceUse.Industrial),
        Piece("farm.anvil", "Anvil", PieceCategory.Farm, "Anvil01", PieceUse.Industrial),
        Piece("farm.stable-coastal", "Coastal stable", PieceCategory.Farm, "AnvilLCStable01", PieceUse.Industrial),
        Piece("farm.well-stone", "Stone well", PieceCategory.Farm, "AnvilWell01", PieceUse.Any),
        Piece("farm.log-pile", "Log pile", PieceCategory.Farm, "FireLogPile01", PieceUse.Any),
        Piece("farm.barrel-huge", "Great barrel", PieceCategory.Farm, "BarrelHuge01", PieceUse.Industrial),
        Piece("farm.fire-pit", "Fire pit", PieceCategory.Farm, "FirePitFrame", PieceUse.Any),
        Piece("farm.dock", "Wooden dock", PieceCategory.Farm, "AnvilDock01", PieceUse.Industrial),
        Piece("farm.platform", "Wooden platform", PieceCategory.Farm, "AnvilPlatform01", PieceUse.Any),
        Piece("fence.rail", "Rail fence", PieceCategory.Fences, "FenceLent01", PieceUse.Any),
        Piece("fence.rail-three", "Rail fence, three rails", PieceCategory.Fences, "FenceLentTri01", PieceUse.Any),
        Piece("fence.rail-end", "Rail fence end post", PieceCategory.Fences, "FencePostTriEnd", PieceUse.Any),
        Piece("fence.rail-corner", "Rail fence corner post", PieceCategory.Fences, "FencePostTriCorner", PieceUse.Any),
        Piece("fence.rickety", "Rickety fence", PieceCategory.Fences, "RicketyFence01", PieceUse.Any),
        Piece("fence.middle", "Boarded fence, tall", PieceCategory.Fences, "FenceMid01", PieceUse.Any),
        Piece("fence.end", "Boarded fence end, tall", PieceCategory.Fences, "FenceEnd02", PieceUse.Any),
        Piece("fence.post", "Boarded fence post, tall", PieceCategory.Fences, "FencePost01", PieceUse.Any),
        Piece("fence.wood-post", "Wooden post", PieceCategory.Fences, "WoodPost01", PieceUse.Any),
        Piece("fence.corner", "Fence corner", PieceCategory.Fences, "CornerFenceFull", PieceUse.Any),
        Piece("fence.corner-low", "Fence corner, low", PieceCategory.Fences, "CornerFenceSmall", PieceUse.Any),
        Piece("fence.low", "Boarded fence, low", PieceCategory.Fences, "FenceMid01small", PieceUse.Any),
        Piece("fence.low-end", "Boarded fence end, low", PieceCategory.Fences, "FenceEnd01small", PieceUse.Any),
        Piece("fence.gate", "Fence gate", PieceCategory.Fences, "GateFence", PieceUse.Any),
        // The game's lights: each player's game draws a light form's own light and flame (the SDK's props stand them)
        Light("light.candle", "Fat candle", "CandleFat01Yellow256"),
        Light("light.candle-small", "Small candle", "CandleFat02Yellow128"),
        Light("light.candlestick", "Candlestick", "Candlestick01Yellow128"),
        Light("light.candelabra", "Candelabra", "Candelabra01Yellow256"),
        Light("light.floor-candlestick", "Floor candlestick", "CandlestickFloor01Yellow512"),
        Light("light.floor-candlestick-iron", "Iron floor candlestick", "CandlestickFloor02Orange384"),
        Light("light.chandelier", "Chandelier", "Chandelier01Yellow512"),
        Light("light.chandelier-iron", "Iron chandelier", "Chandelier02Orange512"),
        Light("light.chandelier-grand", "Grand chandelier", "Chandelier03Yellow768"),
        Light("light.sconce", "Wall sconce", "LampSconce01Yellow256"),
        Light("light.sconce-tall", "Tall wall sconce", "LampSconce02Yellow400"),
        Light("light.lamp-hanging", "Hanging iron lamp", "LightsIronLampHangingShort400"),
        Light("light.lamp-hanging-long", "Long hanging lamp", "LightsIronLampHangingLong350"),
        Light("light.lamp-outdoor", "Outdoor hanging lamp", "IronOutdoorLampHangingYellow300"),
        Light("light.lamp-post", "Lamp post", "IronOutdoorLampPostYellow384"),
        Light("light.anvil-lamp", "Coastal lamp", "AnvilLamp380"),
        // The remaster's own fires (the game shows Oblivion's fire forms with its own prefabs, not their 2006 effects): a
        // Niagara system each, walked through, with a light of the mode's own
        Fire("fire.brazier", "Brazier fire", "NS_FireBrazier", 700f),
        Fire("fire.campfire", "Campfire flames", "NS_Static_Campfire_01", 900f),
        Fire("fire.bonfire", "Bonfire", "NS_Static_Bonfire_Big_01", 1500f),
        Fire("fire.fireplace", "Fireplace fire", "NS_Static_Fireplace", 800f),
        Fire("fire.ground", "Fire on the ground", "NS_Static_GroundFire_01", 600f),
        Fire("fire.torch", "Torch flame", "NS_Static_Torch_01", 500f),
        Fire("fire.candle", "Candle flame", "NS_Static_Candle_01", 250f),
        // Doors the game animates where they stand. Each is one the game places only so, never as a door leading elsewhere,
        // and the animated doors of the TesterPlayground plugin near Aleswell are among them
        Door("door.coastal-cottage", "Coastal cottage door", "AnvilLCdoorAnim01", "0x00014891"),
        Door("door.coastal-town", "Coastal town house door", "AnvilDoorMCAnim01", "0x000096C9"),
        Door("door.coastal-fine", "Coastal fine door", "AnvilDoorUCAnim01", "0x000147BB"),
        Door("door.chorrol", "Chorrol door", "ChorrolDoorMiddleAnim02", "0x00028E61"),
        Door("door.imperial", "Imperial City door", "ICDoorAnim", "0x0003AD69"),
        Door("door.palace", "Palace door", "ICPalaceAnimDoor01", "0x000B98A2"),
        Door("door.tower", "Tower door", "CastleTowerDoor01Anim", "0x0002B9EB"),
        Door("door.plain", "Plain wooden door", "doorfulllower", "0x0002318B"),
        Door("door.bruma", "Bruma door", "BruDoorUpperFull02", "0x00049180"),
        Door("door.reinforced", "Reinforced door", "SkDoorMiddleInt01", "0x0002EEDC"),
        Door("door.leyawiin", "Leyawiin door", "LeyawiinMiddleDoorInt01", "0x0003E0EE"),
        // Doors into the plot's home: forms the game places as house front doors, which lead elsewhere and never swing
        HomeDoor("door.home-farmhouse", "Farmhouse door, into the home", "FarmHouseDoor01", "0x000253B0"),
        HomeDoor("door.home-imperial", "Imperial City door, into the home", "ICDoor04", "0x0001D357"),
        HomeDoor("door.home-coastal", "Coastal cottage door, into the home", "AnvilLCdoor01", "0x00010570"),
        HomeDoor("door.home-cheydinhal", "Cheydinhal door, into the home", "CheydinhalDoor01", "0x00005517"),
        HomeDoor("door.home-leyawiin", "Leyawiin door, into the home", "LeyawiinLowerDoor01", "0x0001E86E"),
        HomeDoor("door.home-skingrad", "Skingrad door, into the home", "SkModularDoor01", "0x0002D156"),
        new PieceSettings
        {
            Key = HomeMarkerKey,
            Name = "Door marker: where one comes into the home, or out of it",
            Category = PieceCategory.Doors,
            Asset = "/Game/ArtOriginal/meshes/SM_markerteleport_editormarker.SM_markerteleport_editormarker",
            Scale = 1f,
            Use = PieceUse.Any,
            Collides = false,
            HomeMarker = true,
        },
        Door("door.cellar", "Cellar door", "Undgrddoorfull01", "0x000231F9"),
        Door("door.ship", "Ship's door", "BoatDoorAnim01New", "0x00014B9A"),
        Door("gate.farm", "Farm gate", "FenceGateAnimation", "0x0004E905"),
        Door("gate.stick", "Stick fence gate", "RicketyFenceGate01", "0x0004EA55"),
        Door("gate.wooden", "Wooden gate", "StoneWallGateDoor01", "0x0002595F"),
        Door("gate.iron", "Iron gate", "StoneWallGateDoor02", "0x00026702"),
        Object("furniture.bed", "Bed", FurnitureFolder, "LCBed01R", PieceObject.Furniture, "0x0002F3F3"),
        Object("furniture.bed-double", "Double bed", FurnitureFolder, "MCDoubleBed01LR", PieceObject.Furniture, "0x0002ED01"),
        Object("furniture.chair", "Chair", FurnitureFolder, "LCChair01F", PieceObject.Furniture, "0x0002F18A"),
        Object("furniture.stool", "Stool", FurnitureFolder, "LCStool01F", PieceObject.Furniture, "0x0002F19F"),
        Object("furniture.bench", "Bench", FurnitureFolder, "LCBench01Fall", PieceObject.Furniture, "0x0001FD77"),
        Object("furniture.bed-plain-double", "Double bed, plain", FurnitureFolder, "LCBed03LR", PieceObject.Furniture, "0x0002F183"),
        Object("furniture.bed-town", "Town bed", FurnitureFolder, "MCSingleBed01R", PieceObject.Furniture, "0x0002ED06"),
        Object("furniture.bed-fine", "Fine bed", FurnitureFolder, "UCSingleBed01R", PieceObject.Furniture, "0x0002EEAB"),
        Object("furniture.bed-fine-double", "Fine double bed", FurnitureFolder, "UCDoubleBed01LR", PieceObject.Furniture, "0x0002EEB8"),
        Object("furniture.chair-town", "Town chair", FurnitureFolder, "MCChair01F", PieceObject.Furniture, "0x0002F1AD"),
        Object("furniture.chair-fine", "Fine chair", FurnitureFolder, "UCChair01F", PieceObject.Furniture, "0x0002ED35"),
        Object("furniture.stool-town", "Town stool", FurnitureFolder, "MCStool01F", PieceObject.Furniture, "0x0002F1AF"),
        Object("furniture.bench-town", "Town bench", FurnitureFolder, "MCBench02F", PieceObject.Furniture, "0x0002ECE7"),
        Object("furniture.bench-fine", "Fine bench", FurnitureFolder, "UCBench01F", PieceObject.Furniture, "0x0002F1E0"),
        Piece("furniture.table-2", "Table, long", PieceCategory.Furniture, "LowerClasstable02", PieceUse.Any),
        Piece("furniture.bar", "Bar counter", PieceCategory.Furniture, "LowerClassBar01", PieceUse.Any),
        Piece("furniture.fireplace", "Fireplace", PieceCategory.Furniture, "Fireplace01", PieceUse.Any),
        Piece("furniture.table", "Table", PieceCategory.Furniture, "LowerClasstable01", PieceUse.Any),
        Object("furniture.chest", "Chest", ContainerFolder, "ChestClutterLower01Empty", PieceObject.Container, "0x000086C1"),
        Object("furniture.cupboard", "Cupboard", ContainerFolder, "CupboardClothesMiddleEmpty", PieceObject.Container, "0x000086C3"),
        Object("furniture.drawers", "Chest of drawers", ContainerFolder, "DrawerClutterLowerEmpty", PieceObject.Container, "0x000086BD"),
        Object("furniture.chest-town", "Town chest", ContainerFolder, "ChestClutterMiddle01Empty", PieceObject.Container, "0x000086C4"),
        Object("furniture.chest-fine", "Fine chest", ContainerFolder, "ChestClutterUpper02Empty", PieceObject.Container, "0x000086C5"),
        Object("furniture.cupboard-fine", "Fine cupboard", ContainerFolder, "CupboardClutterUpperEmpty", PieceObject.Container, "0x000C5532"),
        Object("furniture.desk", "Desk", ContainerFolder, "DeskClutterUpperEmpty", PieceObject.Container, "0x000C5531"),
        Object("furniture.wardrobe", "Wardrobe", ContainerFolder, "DrawerClutterUpperClothing01Empty", PieceObject.Container, "0x000086BE"),
        Piece("furniture.shelves", "Shelves", PieceCategory.Furniture, "LowerClassShelves01", PieceUse.Any),
        Piece("decoration.barrel", "Barrel", PieceCategory.Decoration, "LowerClassBarrel01", PieceUse.Any),
        Piece("decoration.rug", "Rug", PieceCategory.Decoration, "LowerClassRug01", PieceUse.Any),
        Piece("decoration.rug-2", "Rug, striped", PieceCategory.Decoration, "LowerClassRug02", PieceUse.Any),
        Piece("decoration.rug-coastal", "Coastal rug", PieceCategory.Decoration, "AnvilRugMid01", PieceUse.Any),
        Piece("decoration.painting", "Painting", PieceCategory.Decoration, "AnvilPicture01", PieceUse.Any),
        Piece("decoration.curtain", "Curtain", PieceCategory.Decoration, "AnvilCurtain01", PieceUse.Any),
        // The game's castle banners are cloth on a skeletal mesh, which a prop does not draw: the key keeps a static one
        new() { Key = "decoration.banner", Name = "Banner", Category = PieceCategory.Decoration, Asset = ImperialBanner, Scale = 1f, Use = PieceUse.Any },
        Piece("decoration.tree-bench", "Bench round a tree", PieceCategory.Decoration, "AnvilTreeBench01", PieceUse.Any),
    ];

    // The drawer's tabs that list the asset catalog's props under their own pieces, and what each searches it for. A
    // server that lists its own replaces these whole.
    public List<PresetSearchSettings> PresetSearches { get; set; } =
    [
        Preset(PieceCategory.Houses, [], ["architecture"], "house"),
        Preset(PieceCategory.Floors, [], [], "floor"),
        Preset(PieceCategory.Farm, [], [], "farm"),
        Preset(PieceCategory.Fences, [], [], "fence"),
        Preset(PieceCategory.Doors, [PropType.Door], [], string.Empty),
        Preset(PieceCategory.Lights, [PropType.Light], [], string.Empty),
        // What burns or shines without being a light form: its blueprint gives the light
        Preset(PieceCategory.Lights, [], [], "brazier torch fireplace forge campfire firepit chandelier candelabra candle sconce lantern lamp"),
        Preset(PieceCategory.Furniture, [], ["furniture"], string.Empty),
        Preset(PieceCategory.Decoration, [], ["clutter"], string.Empty),
    ];

    // The most pieces a home holds. The staff on duty build past it.
    public int MostPiecesInHome { get; set; } = 300;

    // The interiors a plot's home may be, which its owner chooses from. A server that lists its own replaces these whole.
    public List<HomeInteriorSettings> HomeInteriors { get; set; } = ShippedHomeInteriors.All();

    // The shells of the game's houses' interiors: a home door placed on a plot whose home nobody has been in yet makes the
    // home the shell of the building nearest to it. A server that lists its own replaces these whole.
    public List<HouseShellSettings> HouseShells { get; set; } = ShippedHouseShells.All();

    // The interior a shell stands in (one of homeInteriors, by key), so far off its own rooms, in the game's units, that
    // nothing of them shows. Whoever comes in is held still until they press a move key, while the shell stands, or at most
    // this long.
    public string ShellInterior { get; set; } = "aleswell";

    public float ShellAwayX { get; set; } = 30000f;

    public int ShellHoldSeconds { get; set; } = 30;

    // The shell of a plot whose houses have none of their own (by the building's editor id).
    public string ShellFallback { get; set; } = "HouseLower01";

    // The kits of the game's house parts, each mesh a piece of the Kits category. A server that lists its own replaces
    // these whole.
    public List<KitSettings> Kits { get; set; } = ShippedKits.All();

    // What building takes: the materials, and the rules of what each piece costs. A piece no rule matches costs nothing.
    public List<MaterialSettings> Materials { get; set; } =
    [
        new() { Key = Plank, Name = "Plank", Items = ["custom:jobs.firewood"] },
        new() { Key = Stone, Name = "Stone Brick", Items = ["0x00025946", "0x00025947", "0x00025948", "0x00025949", "0x0002594A"] },
        new() { Key = Iron, Name = "Iron Ore", Items = ["0x040014C0"] },
    ];

    public List<CostRuleSettings> CostRules { get; set; } =
    [
        Cost(words: ["fireplace", "hearth"], cost: Of(stone: 5)),
        Cost(pieces: ["farm.forge"], cost: Of(stone: 6, iron: 2)),
        Cost(pieces: ["farm.anvil"], cost: Of(iron: 4)),
        Cost(pieces: ["farm.well", "farm.well-stone"], cost: Of(stone: 8)),
        Cost(pieces: ["farm.fire-pit"], cost: Of(stone: 3)),
        Cost(pieces: ["house.tent-*"], cost: Of(plank: 4)),
        Cost(pieces: ["house.frame-*"], cost: Of(plank: 12)),
        Cost(pieces: ["house.inn"], cost: Of(plank: 50, stone: 20, iron: 4)),
        Cost(category: PieceCategory.Houses, cost: Of(plank: 30, stone: 10, iron: 2)),
        Cost(pieces: ["farm.stable*"], cost: Of(plank: 20)),
        Cost(pieces: ["floor.brick*"], cost: Of(stone: 4)),
        Cost(category: PieceCategory.Floors, cost: Of(plank: 3)),
        Cost(category: PieceCategory.Kits, cost: Of(plank: 2)),
        Cost(objectKind: PieceObject.Container, cost: Of(plank: 2, iron: 1)),
        Cost(objectKind: PieceObject.Door, cost: Of(plank: 3, iron: 1)),
        Cost(objectKind: PieceObject.Furniture, cost: Of(plank: 2)),
        Cost(category: PieceCategory.Lights, cost: Of(iron: 1)),
        Cost(category: PieceCategory.Fences, cost: Of(plank: 1)),
        Cost(size: PropSize.Large, cost: Of(plank: 6, stone: 2)),
        Cost(size: PropSize.Medium, cost: Of(plank: 3)),
        Cost(cost: Of(plank: 1)),
    ];

    private static CostRuleSettings Cost(Dictionary<string, int> cost, List<string>? pieces = null, List<string>? words = null,
        PieceCategory? category = null, PieceObject? objectKind = null, PropSize? size = null) =>
        new() { Pieces = pieces ?? [], Words = words ?? [], Category = category, Object = objectKind, Size = size, Cost = cost };

    private static Dictionary<string, int> Of(int plank = 0, int stone = 0, int iron = 0) =>
        new Dictionary<string, int> { [Plank] = plank, [Stone] = stone, [Iron] = iron }.Where(each => each.Value > 0).ToDictionary();

    // The drawer's whole catalogue: the pieces, then every kit's parts.
    public IEnumerable<PieceSettings> ListPieces() => Pieces.Concat(Kits.SelectMany(kit => kit.ToPieces()));

    // A server owner's mistake stops the mod at start rather than turning into a rule nobody meant.
    public void Check()
    {
        if (Materials.Count == 0 || Materials.Any(material => string.IsNullOrWhiteSpace(material.Key) || string.IsNullOrWhiteSpace(material.Name)
                || material.Items.Count == 0 || material.Items.Any(item => !MaterialItems.IsItem(item)))
            || Materials.Select(material => material.Key).Distinct(StringComparer.Ordinal).Count() != Materials.Count)
            throw new InvalidOperationException("building in config.json: every material needs a key of its own, a name and items, each \"0x...\" or \"custom:<key>\".");

        var materialKeys = Materials.Select(material => material.Key).ToHashSet(StringComparer.Ordinal);
        if (CostRules.Any(rule => rule.Cost.Count == 0 || rule.Cost.Any(each => !materialKeys.Contains(each.Key) || each.Value < 1)))
            throw new InvalidOperationException("building in config.json: every cost rule names one or more materials, each a key of materials and a count of 1 or more.");

        if (MostTiles < 1 || PlotHeight <= 0f || PlotPrice < 0 || PlotWeeklyTax < 0 || PlotsPerCharacter < 1)
            throw new InvalidOperationException("building in config.json: mostTiles and plotsPerCharacter must be 1 or more, plotHeight above 0, plotPrice and plotWeeklyTax 0 or more.");

        if (ShowPiecesWithinMetres < 1 || MostPiecesOnServer < 1 || MostPiecesOnPlayerPlot < 1 || MostBuildersOnPlot < 0)
            throw new InvalidOperationException("building in config.json: showPiecesWithinMetres, mostPiecesOnServer and mostPiecesOnPlayerPlot must be 1 or more, mostBuildersOnPlot 0 or more.");

        if (MostPiecesInHome < 1)
            throw new InvalidOperationException("building in config.json: mostPiecesInHome must be 1 or more.");

        var interiors = new HashSet<string>(StringComparer.Ordinal);
        foreach (var interior in HomeInteriors)
        {
            if (string.IsNullOrWhiteSpace(interior.Key) || interior.Key.Length > PlotBook.MostPieceLength || !interiors.Add(interior.Key)
                || string.IsNullOrWhiteSpace(interior.Name) || interior.Cells.Count == 0 || interior.Cells.Any(cell => HomeInteriorSettings.ReadCell(cell) == 0)
                || (interior.Door.Length > 0 && interior.DoorRefId == 0) || interior.HoldSeconds is < 0 or > MostHoldSeconds
                || interior.Starts.Any(start => !IsStart(start))
                || !float.IsFinite(interior.X) || !float.IsFinite(interior.Y) || !float.IsFinite(interior.Z) || !float.IsFinite(interior.Heading))
                throw new InvalidOperationException($"building.homeInteriors in config.json: every interior needs a unique key, a name, its cells in hex, where one arrives, its door in hex or none, a hold of 0 to {MostHoldSeconds} s and its starting pieces by key ('{interior.Key}').");
        }

        if (HomeInteriors.All(interior => interior.Key != ShellInterior) || !float.IsFinite(ShellAwayX) || ShellHoldSeconds is < 0 or > MostHoldSeconds
            || HouseShells.All(shell => !shell.Buildings.Contains(ShellFallback, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"building in config.json: shellInterior must name one of homeInteriors, shellFallback a building of houseShells, shellHoldSeconds 0 to {MostHoldSeconds}.");

        foreach (var shell in HouseShells)
        {
            if (shell.Buildings.Count == 0 || shell.Buildings.Any(string.IsNullOrWhiteSpace) || string.IsNullOrWhiteSpace(shell.Name)
                || shell.Doors.Count == 0 || shell.Doors.Any(door => !IsStart(door.Door) || !float.IsFinite(door.Heading)
                    || !float.IsFinite(door.ArriveX) || !float.IsFinite(door.ArriveY) || !float.IsFinite(door.ArriveZ))
                || shell.Pieces.Count == 0 || shell.Pieces.Any(piece => !IsStart(piece)))
                throw new InvalidOperationException($"building.houseShells in config.json: every shell needs its buildings, a name, a heading, its door and its pieces by key ('{shell.Name}').");
        }

        if (string.IsNullOrWhiteSpace(SignAsset))
            throw new InvalidOperationException("building in config.json: signAsset must name the game's form or mesh a plot's sign stands as.");

        var kits = new HashSet<string>(StringComparer.Ordinal);
        foreach (var kit in Kits)
        {
            if (string.IsNullOrWhiteSpace(kit.Key) || string.IsNullOrWhiteSpace(kit.Name) || !kits.Add(kit.Key) || kit.Meshes.Count == 0
                || !Enum.IsDefined(kit.Use) || kit.Meshes.Any(mesh => !mesh.Contains('/') || mesh.EndsWith('/')))
                throw new InvalidOperationException($"building.kits in config.json: every kit needs a unique key, a name, a use and meshes by their folder ('{kit.Key}').");
        }

        foreach (var preset in PresetSearches)
        {
            if (!Enum.IsDefined(preset.Tab) || preset.Tab is PieceCategory.Props or PieceCategory.Kits
                || preset.Types.Any(type => !Enum.IsDefined(type)) || preset.Categories.Any(string.IsNullOrWhiteSpace)
                || preset.Words.Length > PropIndex.MostTextLength)
                throw new InvalidOperationException($"building.presetSearches in config.json: none of Props and Kits, known record types, categories set and words at most {PropIndex.MostTextLength} letters ('{preset.Tab}').");
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var piece in ListPieces())
        {
            if (string.IsNullOrWhiteSpace(piece.Key) || piece.Key.Length > PlotBook.MostPieceLength || !keys.Add(piece.Key))
                throw new InvalidOperationException($"building.pieces in config.json: every key must be set, unique and at most {PlotBook.MostPieceLength} letters ('{piece.Key}').");

            if (PropKeys.IsProp(piece.Key) || piece.Category == PieceCategory.Props)
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' starts as the asset catalog's props do ('{PropKeys.Prefix}') or is in their category.");

            if (piece.Light is { } light && light.Reach is not (> 0f and <= MostLightReach))
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' has a light reaching more than 0 and at most {MostLightReach} cm, or none.");

            if (string.IsNullOrWhiteSpace(piece.Name) || string.IsNullOrWhiteSpace(piece.Asset) || piece.Scale <= 0f)
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' needs a name, an asset and a scale above 0.");

            if (!Enum.IsDefined(piece.Category) || !Enum.IsDefined(piece.Use) || !Enum.IsDefined(piece.Object))
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' has a category, a use or an object outside the list.");

            if (piece.HomeMarker && (piece.HomeDoor || piece.Object != PieceObject.Mesh))
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' marks where one comes in, so it must be a mesh and no door.");

            if (piece.HomeDoor && piece.Object != PieceObject.Door)
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' leads into the home, so it must stand as a door.");

            if ((piece.Object == PieceObject.Mesh) != (piece.ReadForm() == 0))
                throw new InvalidOperationException($"building.pieces in config.json: '{piece.Key}' needs a form in hex as furniture or a container, and none as a mesh.");
        }
    }

    private static bool IsStart(HomeStartSettings start) =>
        !string.IsNullOrWhiteSpace(start.Piece) && float.IsFinite(start.X) && float.IsFinite(start.Y) && float.IsFinite(start.Z) && float.IsFinite(start.Yaw);

    private static PieceSettings Piece(string key, string name, PieceCategory category, string form, PieceUse use) =>
        new() { Key = key, Name = name, Category = category, Asset = AssetOf(Static, form), Scale = 1f, Use = use };

    private static PieceSettings Object(string key, string name, string folder, string form, PieceObject kind, string id) =>
        new()
        {
            Key = key,
            Name = name,
            Category = PieceCategory.Furniture,
            Asset = AssetOf(folder, form),
            Scale = 1f,
            Use = PieceUse.Any,
            Object = kind,
            Form = id,
        };

    private static PieceSettings Light(string key, string name, string form) =>
        new() { Key = key, Name = name, Category = PieceCategory.Lights, Asset = AssetOf(LightFolder, form), Scale = 1f, Use = PieceUse.Any };

    private static PieceSettings Fire(string key, string name, string system, float reach) =>
        new()
        {
            Key = key,
            Name = name,
            Category = PieceCategory.Lights,
            Asset = $"{EnvironmentEffects}{system}.{system}",
            Scale = 1f,
            Use = PieceUse.Any,
            Collides = false,
            Light = new PieceLightSettings { Reach = reach },
        };

    private static PieceSettings Door(string key, string name, string form, string id) =>
        new()
        {
            Key = key,
            Name = name,
            Category = PieceCategory.Doors,
            Asset = AssetOf(DoorFolder, form),
            Scale = 1f,
            Use = PieceUse.Any,
            Object = PieceObject.Door,
            Form = id,
        };

    private static PieceSettings HomeDoor(string key, string name, string form, string id)
    {
        var door = Door(key, name, form, id);
        door.HomeDoor = true;
        return door;
    }

    private static PresetSearchSettings Preset(PieceCategory tab, List<PropType> types, List<string> categories, string words) =>
        new() { Tab = tab, Types = types, Categories = categories, Words = words };

    private static string AssetOf(string folder, string form) => $"/Game/Forms/worldobjects/{folder}/{form}.{form}";
}
