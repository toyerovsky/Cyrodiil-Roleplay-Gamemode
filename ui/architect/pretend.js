import building from "../../locales/en/building.json";

const ANSWER_MS = 50;
const STEPS = [1, 2, 4, 0];
// The game says a piece fits left of this much of the screen, and not right of it.
const FIT_EDGE = 0.8;
// A click left of this much of the screen picks the table.
const PICK_EDGE = 0.5;
// The picked table's gizmo as the game would project it: its middle and each arrow's tip, in shares of the screen.
const GIZMO = { origin: [0.3, 0.6], x: [0.38, 0.64], y: [0.36, 0.53], z: [0.3, 0.48], rings: [] };
// The turning gizmo's rings round x, y and z, as a game would project them: flattened ellipses round the middle.
const RING_POINTS = 32;
const ring = (wide, high, lean) =>
  Array.from({ length: RING_POINTS }, (_, at) => {
    const angle = (at / RING_POINTS) * 2 * Math.PI;
    return [0.3 + Math.cos(angle) * wide + Math.sin(angle) * lean, 0.6 + Math.sin(angle) * high];
  }).flat();
const TURN_GIZMO = { origin: GIZMO.origin, x: null, y: null, z: null, rings: [ring(0.02, 0.09, 0), ring(0.07, 0.08, 0.02), ring(0.1, 0.03, 0)] };
const TILES_A_SCREEN = 40;

const FORM = {
  kind: "Residential",
  price: 5000,
  weeklyTax: 100,
  heightMetres: 15,
  mostTiles: 64,
  mostGold: 1000000,
  mostHeightMetres: 100,
  tileCentimetres: 182.857,
};

const CATEGORIES = ["Houses", "Kits", "Floors", "Farm", "Fences", "Doors", "Lights", "Furniture", "Decoration", "Props"];
// The tabs that list the catalog's props under their own pieces, and the kind of prop each one's preset finds here.
const PRESETS = { Houses: null, Floors: null, Farm: "Plant", Fences: null, Doors: "Door", Lights: "Light", Furniture: "Furniture", Decoration: "Other" };

const KITS = [
  { key: "bruma-lower", name: "Bruma house, lower" },
  { key: "coastal-cottage-inside", name: "Coastal cottage, inside" },
];

const PIECES = [
  { key: "house.farmhouse-1", name: "Farmhouse", category: "Houses", use: "Residential" },
  { key: "house.farmhouse-2", name: "Farmhouse, long", category: "Houses", use: "Residential" },
  { key: "house.farmhouse-3", name: "Farmhouse, two floors", category: "Houses", use: "Residential" },
  { key: "house.lower-1", name: "Town house", category: "Houses", use: "Residential" },
  { key: "house.lower-2", name: "Town house, narrow", category: "Houses", use: "Residential" },
  { key: "house.tent-1", name: "Tent", category: "Houses", use: "Any" },
  { key: "kit.brumahouselower01_wall_a", name: "Wall A (01)", category: "Kits", use: "Residential", kit: "bruma-lower" },
  { key: "kit.brumahouselower01_wall_b", name: "Wall B (01)", category: "Kits", use: "Residential", kit: "bruma-lower" },
  { key: "kit.brumahouselower01_roofsupports_a", name: "Roof supports A (01)", category: "Kits", use: "Residential", kit: "bruma-lower" },
  { key: "kit.anvillchouse_balk_a_01", name: "Balk A 01", category: "Kits", use: "Residential", kit: "coastal-cottage-inside" },
  { key: "floor.brick-large", name: "Brick floor, large", category: "Floors", use: "Any" },
  { key: "floor.boardwalk", name: "Boardwalk", category: "Floors", use: "Any" },
  { key: "farm.stable", name: "Stable", category: "Farm", use: "Industrial" },
  { key: "farm.hay", name: "Hay bale", category: "Farm", use: "Any" },
  { key: "farm.well", name: "Well", category: "Farm", use: "Any" },
  { key: "fence.rail", name: "Rail fence", category: "Fences", use: "Any" },
  { key: "fence.rail-end", name: "Rail fence end post", category: "Fences", use: "Any" },
  { key: "door.coastal-cottage", name: "Coastal cottage door", category: "Doors", use: "Any" },
  { key: "gate.farm", name: "Farm gate", category: "Doors", use: "Any" },
  { key: "light.chandelier", name: "Chandelier", category: "Lights", use: "Any" },
  { key: "furniture.bed", name: "Bed", category: "Furniture", use: "Any" },
  { key: "furniture.table", name: "Table", category: "Furniture", use: "Any" },
  { key: "furniture.chest", name: "Chest", category: "Furniture", use: "Any" },
  { key: "decoration.barrel", name: "Barrel", category: "Decoration", use: "Any" },
];

// The pieces go to the page in two parts, as the server sends a big catalogue.
const HALF = Math.ceil(PIECES.length / 2);

// What a piece costs as the server's shipped rules price it, roughly, and what a player's pack holds.
const COSTS = {
  Houses: { plank: 30, stone: 10, iron: 2 },
  Kits: { plank: 2 },
  Floors: { plank: 3 },
  Farm: { stone: 8 },
  Fences: { plank: 1 },
  Doors: { plank: 3, iron: 1 },
};
const costOf = (amounts) => Object.entries(amounts ?? { plank: 1 }).map(([material, count]) => ({ material, count }));
const PROP_COSTS = { Large: { plank: 6, stone: 2 }, Medium: { plank: 3 } };
const MATERIALS = [
  { key: "plank", name: "Plank", count: 12 },
  { key: "stone", name: "Stone Brick", count: 4 },
  { key: "iron", name: "Iron Ore", count: 1 },
];
const PRICED = PIECES.map((piece) => ({ ...piece, cost: costOf(COSTS[piece.category]) }));

const PLOT = { id: 3, kind: "Residential", width: 12, depth: 8, heightMetres: 15, price: 5000, weeklyTax: 100, pieces: 4, isHome: false, home: "" };

// The interiors a plot's home may be, as the server ships them.
const INTERIORS = [
  { key: "shack", name: "Waterfront shack", picture: "shack" },
  { key: "bravil", name: "Bravil house", picture: "bravil" },
  { key: "leyawiin", name: "Leyawiin house", picture: "leyawiin" },
  { key: "cheydinhal", name: "Cheydinhal house", picture: "cheydinhal" },
  { key: "bruma", name: "Bruma house", picture: "bruma" },
  { key: "arborwatch", name: "Arborwatch", picture: "arborwatch" },
  { key: "aleswell", name: "Aleswell farmhouse", picture: "aleswell" },
];

// Building inside the Bruma house, the home of the plot: no tiles, no sign, a most of its own.
const HOME = { id: 9, width: 0, depth: 0, pieces: 2, mostPieces: 300, isHome: true, home: "bruma" };
// The pieces standing on the plot, and where the game would show each one's middle on the screen.
const PLOT_PIECES = [
  { id: 101, key: "furniture.table", at: [0.3, 0.6], collides: true },
  { id: 102, key: "house.lower-1", at: [0.62, 0.4], collides: true },
  { id: 103, key: "light.chandelier", at: [0.66, 0.5], collides: true },
  { id: 104, key: "decoration.barrel", at: [0.7, 0.62], collides: true },
];
const NEAR = [
  { id: 3, kind: "Residential", width: 12, depth: 8, pieces: 4, metres: 0 },
  { id: 7, kind: "Industrial", width: 20, depth: 16, pieces: 0, metres: 42 },
];

// A stand-in for the game's drawing of a piece: a shape in the piece's own colour.
const picture = (index) =>
  "data:image/svg+xml;base64," +
  btoa(
    `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64"><rect width="64" height="64" fill="#2f2416"/>` +
      `<path d="M10 50 L32 18 L54 50 Z" fill="hsl(${(index * 47) % 360} 35% 55%)"/></svg>`,
  );

// The asset catalog's props as the server's search finds them: more than a page, so Show more has something to add. The
// last one's picture never loads, so the game draws it.
const PROP_PAGE = 48;
const PROP_NAMES = [
  ["Bed", "LCBed03L", "Furniture", [184, 231, 80]],
  ["Iron Lamp Hanging Short", "LightsIronLampHangingShort400", "Light", [32, 32, 157]],
  ["Chest", "ChestClutterLower01Empty", "Container", [110, 60, 70]],
  ["Barrel", "LowerClassBarrel01", "Other", [70, 70, 100]],
  ["Monkshood", "Monkshood", "Plant", [40, 40, 60]],
  ["Anvil Door MC Anim", "AnvilDoorMCAnim01", "Door", [130, 20, 260]],
];
const PROPS = Array.from({ length: PROP_PAGE + 12 }, (_, index) => {
  const [name, editorId, kind, size] = PROP_NAMES[index % PROP_NAMES.length];
  const number = Math.floor(index / PROP_NAMES.length);
  return {
    key: `prop.${editorId.toLowerCase()}${number || ""}`,
    name: number ? `${name} ${number + 1}` : name,
    editorId: `${editorId}${number || ""}`,
    kind,
    size,
    placements: 100 - index,
    picture: index === PROP_PAGE + 11 ? "https://catalog.invalid/none.webp" : picture(index + 3),
    description: `A ${name.toLowerCase()} of the game.`,
    cost: costOf(PROP_COSTS[Math.max(...size) >= 500 ? "Large" : Math.max(...size) >= 200 ? "Medium" : "Small"]),
  };
});

// A plural text reads in its "other" form.
const say = (key, args = {}) => (typeof building[key] === "object" ? building[key].other : building[key]).replace(/\{(\w+)\}/g, (match, name) => (name in args ? String(args[name]) : match));

// #house: the town house on the plot is picked. #choose: /abuild off a plot, the plots near to choose from. #far: none near. #picked: the table on the plot is picked. #mark: the staff mark a new plot. #marked: one is marked, its form open.
// #player: B gave the player their own view. #polish: the page in Polish. #blank: no picture drawn yet. #own: a player, not
// the staff, building on their own plot, one builder let build there and a faction to share it with. #home: that player
// building inside the plot's home.
const SCENARIOS = {
  "": { tool: "Build" },
  choose: { tool: "Choose" },
  far: { tool: "Choose", far: true },
  blank: { tool: "Build", blank: true },
  picked: { tool: "Build", selected: "furniture.table" },
  house: { tool: "Build", selected: "house.lower-1" },
  mark: { tool: "Mark" },
  marked: { tool: "Mark", marked: [12, 8] },
  player: { tool: "Build", player: true },
  polish: { tool: "Build", locale: "pl" },
  own: { tool: "Build", own: true },
  home: { tool: "Build", own: true, home: true },
};

// A plot of a player's own: the most pieces it holds, and who builds on it with them.
const SALE = { forSale: false, salePrice: 5000, mostSalePrice: 10_000_000 };
const OWN_PLOT = { mostPieces: 100, owner: true, builders: [{ character: 41, name: "Marcus Varro" }], sharedWithFaction: false, hasFaction: true, ...SALE };
const NOBODY_ELSE = { mostPieces: 0, owner: false, builders: [], sharedWithFaction: false, hasFaction: false, ...SALE };

export function pretendGame(readym) {
  const scenario = SCENARIOS[location.hash.slice(1)] ?? SCENARIOS[""];
  const state = {
    tool: scenario.tool,
    plot: scenario.tool === "Build" ? { ...PLOT, ...(scenario.own ? OWN_PLOT : NOBODY_ELSE), ...(scenario.home ? HOME : {}) } : null,
  };
  let step = 0;
  let carried = null;
  let fits = false;
  let selected = scenario.selected ?? "";
  let pending = null;
  let markFrom = null;

  const later = (act) => setTimeout(act, ANSWER_MS);
  const view = () => ({
    tool: state.tool,
    staff: !scenario.own,
    plot: state.plot,
    plots: state.tool === "Choose" && !scenario.far ? NEAR : [],
    kits: KITS,
    categories: CATEGORIES,
    presets: Object.keys(PRESETS),
    form: FORM,
    interiors: INTERIORS,
    pays: !!scenario.own,
    materials: MATERIALS,
  });
  const send = () => later(() => readym.emit("State", JSON.stringify(view())));
  const answer = (text, done) => later(() => readym.emit("Answer", text, done));
  const fit = (x) => {
    fits = x < FIT_EDGE;
    readym.emit("Fit", fits ? "Fits" : "Outside");
  };
  const mark = (x, y) => {
    const width = Math.max(1, Math.round(Math.abs(x - markFrom[0]) * TILES_A_SCREEN));
    const depth = Math.max(1, Math.round(Math.abs(y - markFrom[1]) * TILES_A_SCREEN));
    readym.emit("Marked", width, depth);
  };
  const name = (key) => [...PIECES, ...PROPS].find((piece) => piece.key === key)?.name ?? key;
  const findProps = ({ ask, tab, text, kind, size, first }) => {
    const words = text.toLowerCase().split(/[^\p{L}\p{N}]+/u).filter(Boolean);
    const longest = (prop) => Math.max(...prop.size);
    const sized = { Any: () => true, Tiny: (cm) => cm < 50, Small: (cm) => cm >= 50 && cm < 200, Medium: (cm) => cm >= 200 && cm < 500, Large: (cm) => cm >= 500 };
    const all = PROPS.filter(
      (prop) =>
        words.every((word) => `${prop.name} ${prop.editorId}`.toLowerCase().includes(word)) &&
        (kind === "Any" || prop.kind === kind) &&
        (tab === "Props" || prop.kind === PRESETS[tab]) &&
        sized[size](longest(prop)),
    );
    const page = all.slice(first, first + PROP_PAGE);
    return { ask, ready: true, total: all.length, first, props: page };
  };
  // The picked pieces, the selected one first, and the gizmo, as the game would project it near the middle of the screen.
  let picked = [];
  let gizmoTool = "Move";
  const gizmoJson = () => JSON.stringify(gizmoTool === "Turn" ? TURN_GIZMO : GIZMO);
  const pickIds = (ids) => {
    picked = ids.filter((id) => onPlot.some((piece) => piece.id === id));
    const lead = onPlot.find((piece) => piece.id === picked.at(-1));
    selected = lead?.key ?? "";
    readym.emit("Selected", selected);
    readym.emit("Picked", picked.length ? [lead.id, ...picked.slice(0, -1)].join(",") : "");
    readym.emit("Gizmo", picked.length ? gizmoJson() : "");
  };
  const pick = (key) => pickIds(onPlot.filter((piece) => piece.key === key).map((piece) => piece.id));
  const sendPlotPieces = () => readym.emit("PlotPieces", JSON.stringify(onPlot.map(({ id, key, collides }) => ({ id, key, collides }))));
  let onPlot = [...PLOT_PIECES];
  let boxFrom = null;

  // The pretend game takes back one change, a table removed, then has nothing more to undo.
  const scenarioUndos = 1;
  let undone = 0;

  readym.onSend((message, args) => {
    const [x, y, piece] = args;
    switch (message) {
      case "ArchitectReady":
        if (scenario.locale) readym.emit("Locale", scenario.locale);
        readym.emit("Step", STEPS[step]);
        readym.emit("Pieces", JSON.stringify(PRICED.slice(0, HALF)), true);
        readym.emit("Pieces", JSON.stringify(PRICED.slice(HALF)), false);
        readym.emit("State", JSON.stringify(view()));
        if (state.tool === "Build") sendPlotPieces();
        if (selected) pick(selected);
        if (scenario.marked) readym.emit("Marked", ...scenario.marked);
        if (scenario.player) readym.emit("PlayerView", true);
        if (!scenario.blank) PIECES.forEach((each, index) => readym.emit("Picture", each.key, picture(index)));
        break;
      case "ArchitectGrab":
        if (piece) {
          carried = piece;
          fit(x);
        } else if (state.tool === "Mark") {
          markFrom = [x, y];
          readym.emit("Marked", 1, 1);
        } else if (x < PICK_EDGE) {
          // A click picks, the piece is carried once the mouse moves
          pending = "furniture.table";
          pick(pending);
        } else {
          // Over the ground: a box, which picks what it holds, adding with Ctrl or Shift
          boxFrom = [x, y, args[3] || args[4]];
          readym.emit("Box", [x, y, x, y].join(","));
        }
        break;
      case "ArchitectPoint":
        if (boxFrom) {
          readym.emit("Box", [boxFrom[0], boxFrom[1], x, y].join(","));
          break;
        }
        if (pending) {
          carried = pending;
          pending = null;
          // The game takes the gizmo down while the picked piece is carried
          readym.emit("Gizmo", "");
        }
        if (carried) fit(x);
        else if (markFrom) mark(x, y);
        break;
      case "ArchitectDrop":
        if (boxFrom) {
          const [fromX, fromY, adding] = boxFrom;
          boxFrom = null;
          readym.emit("Box", "");
          const inside = ([atX, atY]) => atX >= Math.min(fromX, x) && atX <= Math.max(fromX, x) && atY >= Math.min(fromY, y) && atY <= Math.max(fromY, y);
          const held = onPlot.filter((each) => inside(each.at)).map((each) => each.id);
          if (Math.abs(x - fromX) < 0.004 && Math.abs(y - fromY) < 0.004) {
            if (!adding) pickIds([]);
          } else {
            pickIds(adding ? [...picked, ...held] : held);
          }
          break;
        }
        if (carried && fits) {
          const moved = carried === selected;
          readym.emit("Fit", "None");
          if (!moved) state.plot.pieces += 1;
          answer(say(moved ? "building.moved" : "building.placed", { name: name(carried) }), true);
          if (!moved) send();
        } else if (carried) {
          readym.emit("Fit", "None");
        } else if (markFrom) {
          mark(x, y);
        }
        if (carried && carried === selected) readym.emit("Gizmo", gizmoJson());
        carried = null;
        pending = null;
        markFrom = null;
        break;
      case "ArchitectCancel":
        carried = null;
        readym.emit("Fit", "None");
        break;
      case "ArchitectTurn":
      case "ArchitectRaise":
        if (selected && !carried) answer(say("building.moved", { name: name(selected) }), true);
        break;
      case "ArchitectStep":
        step = (step + 1) % STEPS.length;
        readym.emit("Step", STEPS[step]);
        break;
      case "ArchitectSetStep":
        step = Math.max(0, STEPS.indexOf(args[0]));
        readym.emit("Step", STEPS[step]);
        break;
      case "ArchitectSetSettle":
      // The view moves only in the game
      case "ArchitectPan":
      case "ArchitectOrbit":
      case "ArchitectZoom":
        break;
      case "ArchitectNudge":
        if (picked.length > 1) answer(say("building.moved_many", { count: picked.length }), true);
        else answer(say("building.moved", { name: name(selected) }), true);
        break;
      case "ArchitectPickPieces":
        pickIds(args[0] ? args[0].split(",").map(Number) : []);
        break;
      case "ArchitectShowPiece":
        break;
      case "ArchitectInviteBuilder":
        state.plot = { ...state.plot, builders: [...state.plot.builders, { character: 40 + state.plot.builders.length + 2, name: `Player ${args[0]}` }] };
        answer(say("building.builder_added", { name: `Player ${args[0]}` }), true);
        send();
        break;
      case "ArchitectRemoveBuilder": {
        const gone = state.plot.builders.find((builder) => builder.character === args[0]);
        state.plot = { ...state.plot, builders: state.plot.builders.filter((builder) => builder.character !== args[0]) };
        answer(say("building.builder_removed", { name: gone?.name ?? "" }), true);
        send();
        break;
      }
      case "ArchitectShellOpacity":
        break;
      case "ArchitectChooseHome": {
        const interior = INTERIORS.find((each) => each.key === args[0]);
        state.plot = { ...state.plot, home: interior.key };
        answer(say("building.home_chosen", { plot: state.plot.id, name: interior.name }), true);
        send();
        break;
      }
      case "ArchitectOfferForSale":
        state.plot = { ...state.plot, forSale: args[0], salePrice: args[0] ? args[1] : state.plot.salePrice };
        answer(args[0] ? say("building.offered_for_sale", { id: state.plot.id, price: args[1] }) : say("building.offer_withdrawn", { id: state.plot.id }), true);
        send();
        break;
      case "ArchitectShareWithFaction":
        state.plot = { ...state.plot, sharedWithFaction: args[0] };
        answer(say(args[0] ? "building.shared_on" : "building.shared_off"), true);
        send();
        break;
      case "ArchitectSetCollision":
        onPlot = onPlot.map((piece) => (picked.includes(piece.id) ? { ...piece, collides: args[0] } : piece));
        answer(say(args[0] ? "building.collision_on" : "building.collision_off", { count: picked.length }), true);
        sendPlotPieces();
        break;
      case "ArchitectChoose": {
        const chosen = NEAR.find((plot) => plot.id === args[0]);
        state.tool = chosen ? "Build" : "Choose";
        state.plot = chosen ? { ...PLOT, id: chosen.id, kind: chosen.kind, width: chosen.width, depth: chosen.depth, pieces: chosen.pieces } : null;
        selected = "";
        send();
        break;
      }
      case "ArchitectRemovePlot":
        answer(say("building.plot_removed", { id: args[0], count: 4 }), true);
        state.tool = "Choose";
        state.plot = null;
        selected = "";
        send();
        break;
      case "ArchitectNewPlot":
        state.tool = "Mark";
        state.plot = null;
        send();
        break;
      case "ArchitectCopy":
        break;
      case "ArchitectPaste":
      case "ArchitectDuplicate":
        state.plot.pieces += 1;
        answer(say("building.placed", { name: name(selected || "furniture.table") }), true);
        send();
        break;
      case "ArchitectBreakApart":
        if (selected === "furniture.table") {
          readym.emit("BreakRefused", "GameObject");
          break;
        }
        answer(say("building.broken_apart", { name: name(selected), count: 8 }), true);
        selected = "";
        pick("");
        break;
      case "ArchitectShowing":
        // The game draws a prop whose catalog picture the page could not load
        args[0]
          .split(",")
          .filter((key) => key.startsWith("prop."))
          .forEach((key) => later(() => readym.emit("Picture", key, picture(PROPS.findIndex((prop) => prop.key === key)))));
        break;
      case "ArchitectSearch":
        later(() => readym.emit("Found", JSON.stringify(findProps(JSON.parse(args[0])))));
        break;
      case "ArchitectLookAround":
        later(() => readym.emit("LooksAround", args[0] && state.tool === "Build"));
        break;
      case "ArchitectSetGizmoTool":
        gizmoTool = args[0];
        if (picked.length) later(() => readym.emit("Gizmo", gizmoJson()));
        break;
      case "ArchitectSetGizmoSpace":
      case "ArchitectSetHeight":
        break;
      case "ArchitectUndo":
        if (undone >= scenarioUndos) {
          answer(say("building.undo_nothing"), false);
          break;
        }
        undone += 1;
        state.plot.pieces += 1;
        answer(say("building.undone_remove", { name: "Table" }), true);
        send();
        break;
      case "ArchitectTurnFront":
        if (state.tool === "Build") answer(say("building.sign_moved"), true);
        break;
      case "ArchitectSnapToFloor":
        answer(say("building.moved", { name: name(selected) }), true);
        break;
      case "ArchitectDelete": {
        const gone = picked.length > 1 ? say("building.removed_many", { count: picked.length }) : say("building.removed", { name: name(selected) });
        answer(gone, true);
        onPlot = onPlot.filter((piece) => !picked.includes(piece.id));
        state.plot.pieces = onPlot.length;
        pickIds([]);
        send();
        sendPlotPieces();
        break;
      }
      case "ArchitectDeselect":
        pickIds([]);
        break;
      case "ArchitectSavePlot": {
        const form = JSON.parse(args[0]);
        state.tool = "Build";
        state.plot = { ...PLOT, id: 4, kind: form.kind, price: form.price, weeklyTax: form.weeklyTax, heightMetres: form.heightMetres, pieces: 0 };
        answer(say("building.plot_made", { id: 4, width: 12, depth: 8 }), true);
        send();
        break;
      }
      case "ArchitectClearPlot":
        readym.emit("Marked", 0, 0);
        break;
      case "ArchitectLeave":
        setTimeout(() => readym.emit("Closed"), 0);
        break;
    }
  });
}
