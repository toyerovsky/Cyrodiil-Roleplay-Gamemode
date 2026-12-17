<script setup>
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, useId, useTemplateRef, watch } from "vue";
import character from "../rp/art/icons/character.webp";
import items from "../rp/art/icons/items.webp";
import keys from "../rp/art/icons/keys.webp";
import lore from "../rp/art/icons/lore.webp";
import world from "../rp/art/icons/world.webp";
import { makeTabId, RpButton, RpChip, RpField, RpKey, RpPanel, RpTabs } from "../rp/index.js";
import { PROP_SEARCH_MOST_LENGTH } from "../shared/limits.js";
import { fill, usePageTexts } from "../shared/locale.js";
import { isComposing, isHeldPress, readCode } from "../shared/press.js";
import { WARE_COLUMNS, WARE_ICONS } from "../trader/wares.js";
import { keyGroups, legendOf } from "./legend.js";

const props = defineProps({ bridge: { type: Object, required: true } });

const FINE_TURN_DEGREES = 1;
// The panel's choices: steps of the grid a tile (0 for none), and how far one turn goes.
const STEPS = [1, 2, 4, 0];
const TURNS = [90, 45, 15, 5];
const HEIGHTS = [1, 5, 10, 25, 50, 100];
// Which way the gizmo and the move keys go: the world's axes, the picked piece's own, or the piece's own by its length.
const GIZMO_SPACES = ["World", "Piece", "PieceSize"];
// What the gizmo does: arrows that move the picked pieces, or rings that turn them (T).
const GIZMO_TOOLS = ["Move", "Turn"];
const FINE_RAISE_CENTIMETRES = 1;
// How far the mouse moves with its button down before a picked piece is carried: less is a click.
const DRAG_PIXELS = 6;
const RIGHT_BUTTON = 2;
// WASD move the view while held, or the picked piece a step a press: forward and right.
const PAN_KEYS = { KeyW: [1, 0], KeyS: [-1, 0], KeyA: [0, -1], KeyD: [0, 1] };
const MIDDLE = 0.5;
// The gizmo's arrows, as the game projects them: a handle shows as grabbed this near the mouse, in shares of the screen
// (as ArchitectWorld.GizmoReach), and its head's length and half width in pixels.
const GIZMO_REACH = 0.02;
const GIZMO_AXES = ["x", "y", "z"];
const HEAD_LENGTH = 14;
const HEAD_HALF = 7;
const LABEL_GAP = 12;
const CENTIMETRES_PER_METRE = 100;
const NO_FIT = "None";

// A category's medallion until the game has drawn the picture of its first piece.
const MEDALLIONS = { Houses: world, Kits: world, Floors: world, Farm: items, Fences: keys, Doors: keys, Lights: lore, Furniture: character, Decoration: lore, Props: items };
const KITS = "Kits";
// The tab of the asset catalog's props, found by a search rather than listed.
const PROPS = "Props";
const PROP_KINDS = ["Any", "Furniture", "Container", "Door", "Light", "Plant", "Other"];
const PROP_SIZES = ["Any", "Tiny", "Small", "Medium", "Large"];
// How long the typing rests before the search goes.
const SEARCH_DELAY_MS = 250;
// A prop's key, as PropKeys.Prefix.
const PROP_PREFIX = "prop.";
const PERCENT = 100;
// The game's own icons the bar and the panels draw, by their file's name in ./art.
const ART = Object.fromEntries(
  Object.entries(import.meta.glob("./art/*.webp", { eager: true, query: "?url", import: "default" })).map(([path, url]) => [
    path.slice("./art/".length, -".webp".length),
    url,
  ]),
);

const { t } = usePageTexts(props.bridge, "architect");

// Architect mode as the server last sent it, null while it is closed.
const view = ref(null);
// The drawer's pieces: [{key, name, category, use, kit}], sent apart from the view as they are many.
const pieces = ref([]);
// The player's own view (B), and the interface hidden (L): then only the world takes the mouse.
const playerView = ref(false);
const hidden = ref(false);
// The mouse is down on the world or on a piece of the catalogue.
const dragging = ref(false);
const fit = ref(NO_FIT);
const refused = ref(null);
const answer = ref(null);
const selected = ref("");
const marked = ref({ width: 0, depth: 0 });
const step = ref(1);
const turnStep = ref(15);
const heightStep = ref(10);
const gizmoSpace = ref("World");
const gizmoTool = ref("Move");
// The view turns in place where it stands (V), as the game says it does.
const lookingAround = ref(false);
// A carried piece settles on what is under it (true) or stands on the plot's ground.
const settle = ref(true);
const category = ref(null);
// The kit the Kits tab shows, null for the first.
const kit = ref(null);
const saving = ref(false);
// What the form's check refused: {field, text}, the field being "price", "weeklyTax", "height" or "size".
const problem = ref(null);
const form = reactive({ kind: "Residential", price: "", weeklyTax: "", height: "" });
// The catalogue over the whole screen: shut as building starts, so a piece can be picked at once; C or Pieces opens it.
const catalogue = ref(false);
// Each piece's picture as the game drew it, a data URL by the piece's key.
const pictures = reactive({});
const panelId = useId();
// The search of the catalog's props: what it asks, and the props found so far, page by page.
const search = reactive({ text: "", kind: "Any", size: "Any" });
const found = ref({ ready: true, total: 0, props: [] });
const searching = ref(false);
// Every prop a search found, by key, so the one picked keeps its name once the search moves on.
const knownProps = reactive({});
// The catalog's pictures the page could not load, by key: the game draws those.
const missingPictures = reactive(new Set());
let ask = 0;
let searchTimer = 0;
// The tab the search last went for: another one starts it again without the words typed.
let searchedTab = null;
let quietText = false;
// The plot's pieces as the server lists them, [{id, key}], every one picked (the selected one first), and the box a drag
// over the plot draws ([x, y, x, y] in shares of the screen, null for none).
const plotPieces = ref([]);
const pickedIds = ref([]);
const box = ref(null);
// The list of the plot's pieces (P), and the words that narrow it.
const listOpen = ref(false);
// The owner's panel of who builds on the plot with them, and the player number typed to let one build.
const buildersOpen = ref(false);
// The chooser of the plot's home, its interior.
const homeOpen = ref(false);
const inviteNumber = ref("");
const salePrice = ref("");
const listFilter = ref("");
// The row last clicked in the list, where a Shift+click picks from.
let listAnchor = null;
// The bar's height follows how its texts wrap: the panel at the left stands in the middle of the screen, or under the
// bar where the middle would reach into it, and scrolls where the screen is too short for it.
const PANEL_GAP = 12;
const barElement = useTemplateRef("bar");
const panelElement = useTemplateRef("side");
const panelBody = useTemplateRef("sideBody");
const panelPlace = reactive({ top: 0, height: 0, barBottom: 0 });
let panelWatch = null;
const measurePanel = () => {
  panelPlace.barBottom = barElement.value?.getBoundingClientRect().bottom ?? 0;
  // The whole panel as tall as its body would be unscrolled: the frame and the padding round it, and all of the body.
  const side = panelElement.value;
  const body = panelBody.value;
  panelPlace.height = side && body ? side.offsetHeight - body.clientHeight + body.scrollHeight : 0;
};
const panelStyle = computed(() => {
  const top = Math.max(panelPlace.barBottom + PANEL_GAP, (screen.height - panelPlace.height) / 2);
  return { top: `${top}px`, transform: "none", maxHeight: `${screen.height - top - PANEL_GAP}px` };
});
// The panels at the right stand under the bar and leave room under them for the picked piece's buttons.
const LIST_ROOM_BELOW = 260;
const listStyle = computed(() => {
  const top = panelPlace.barBottom + PANEL_GAP;
  return { top: `${top}px`, maxHeight: `${Math.max(0, screen.height - top - LIST_ROOM_BELOW)}px` };
});
watch([barElement, panelElement, panelBody], ([bar, side, body]) => {
  panelWatch?.disconnect();
  panelWatch = new ResizeObserver(measurePanel);
  if (bar) panelWatch.observe(bar);
  if (side) panelWatch.observe(side);
  if (body) panelWatch.observe(body);
  measurePanel();
});

// The picked piece's gizmo where the game shows it: {origin, x, y, z, rings}, each point [x, y] in shares of the screen,
// a tip null behind the view or while turning. Rings: one an axis while turning, its points' numbers one after another,
// empty for one not shown. Null for none.
const gizmo = ref(null);
// Where the mouse is over the world, in shares of the screen, and the window's size in pixels.
const hover = ref(null);
const screen = reactive({ width: window.innerWidth, height: window.innerHeight });

// What the mouse carries: {piece}, the key of a drawer's piece or "" for a point of the world. Null when nothing.
let drag = null;
let lastPoint = null;
// Where the button went down, and whether the mouse has gone far enough from there to carry.
let downAt = null;
let carrying = false;
const panning = new Set();
// The right mouse button turning the view: where it was last, and the pixels not sent yet.
let orbitAt = null;
let orbitBy = { across: 0, down: 0 };
let orbitFrame = 0;
let frame = 0;
// Where the mouse last was over the world, for Ctrl+V; and whether Z is held, which turns W and S up and down.
let hoverAt = null;
let heightHeld = false;
// The name of the piece Ctrl+C copied, empty for none.
const copied = ref("");
// The plot a Remove asks about: {id, pieces}, null while none.
const removing = ref(null);
const removeId = useId();

const building = computed(() => view.value?.tool === "Build");
// The staff on duty mark plots, move their fronts and remove them. A player's page offers none of it.
const staff = computed(() => !!view.value?.staff);
const owner = computed(() => !!view.value?.plot?.owner);
// Building inside a home: no tiles, no sign, built on anywhere inside.
const isHome = computed(() => !!view.value?.plot?.isHome);
// How much of a home's walls show while building inside, in percent: seen through by default, so the rooms show.
const SHELL_PERCENT = 60;
const shellPercent = ref(SHELL_PERCENT);
const homeInterior = computed(() => (view.value?.interiors ?? []).find((interior) => interior.key === view.value?.plot?.home) ?? null);
const invitable = computed(() => /^\d{1,5}$/.test(inviteNumber.value.trim()));
const salePriceValid = computed(() => {
  const text = salePrice.value.trim();
  return /^\d{1,8}$/.test(text) && Number(text) >= 1 && Number(text) <= (view.value.plot?.mostSalePrice ?? 0);
});

// The building materials the pack holds, and what a piece costs of them while the builder pays (the staff on duty do not).
// The trader's icon of each material the mod ships, by its key.
const MATERIAL_WARES = { plank: "Plank", stone: "StoneWallStone01", iron: "DL9Gem0IronNugget" };
const materials = computed(() => view.value?.materials ?? []);
const pays = computed(() => !!view.value?.pays);
const heldOf = (key) => materials.value.find((material) => material.key === key)?.count ?? 0;
const materialName = (key) => materials.value.find((material) => material.key === key)?.name ?? key;
const materialIcon = (key) => {
  const place = WARE_ICONS[MATERIAL_WARES[key]];
  return place === undefined ? null : { "--columns": WARE_COLUMNS, "--col": place % WARE_COLUMNS, "--row": Math.floor(place / WARE_COLUMNS) };
};
const costOf = (piece) => (pays.value ? (piece.cost ?? []) : []);
const affords = (piece) => costOf(piece).every((amount) => heldOf(amount.material) >= amount.count);
const amountsText = (amounts) => amounts.map((amount) => fill(t.value.material_amount, { count: amount.count, name: amount.name ?? materialName(amount.material) })).join(", ");
const costLabel = (piece) => fill(affords(piece) ? t.value.cost : t.value.cost_short, { cost: amountsText(costOf(piece)) });
const materialsLabel = computed(() => fill(t.value.materials_held, { materials: amountsText(materials.value) }));

function distanceToSegment(point, from, to) {
  const along = [to[0] - from[0], to[1] - from[1]];
  const length = along[0] * along[0] + along[1] * along[1];
  const share = length > 0 ? Math.min(1, Math.max(0, ((point[0] - from[0]) * along[0] + (point[1] - from[1]) * along[1]) / length)) : 0;
  return Math.hypot(point[0] - from[0] - along[0] * share, point[1] - from[1] - along[1] * share);
}

// The handle the game grabs on a press here: the arrow whose line passes nearest the mouse.
const hotAxis = computed(() => {
  if (!gizmo.value || !hover.value) return null;
  let nearest = GIZMO_REACH;
  let hot = null;
  for (const axis of GIZMO_AXES) {
    const tip = gizmo.value[axis];
    if (!tip) continue;
    const distance = distanceToSegment(hover.value, gizmo.value.origin, tip);
    if (distance <= nearest) {
      nearest = distance;
      hot = axis;
    }
  }
  return hot;
});

// Each ring as its points, [x, y] in shares of the screen, for the ones shown.
const ringPoints = computed(() =>
  (gizmo.value?.rings ?? [])
    .map((flat, index) => ({ axis: GIZMO_AXES[index], points: Array.from({ length: flat.length / 2 }, (_, at) => [flat[at * 2], flat[at * 2 + 1]]) }))
    .filter((ring) => ring.points.length > 1),
);

// The ring the game grabs on a press here: the one whose line passes nearest the mouse.
const hotRing = computed(() => {
  if (!hover.value) return null;
  let nearest = GIZMO_REACH;
  let hot = null;
  for (const ring of ringPoints.value) {
    ring.points.forEach((point, at) => {
      const distance = distanceToSegment(hover.value, point, ring.points[(at + 1) % ring.points.length]);
      if (distance <= nearest) {
        nearest = distance;
        hot = ring.axis;
      }
    });
  }
  return hot;
});

const gizmoRings = computed(() =>
  ringPoints.value.map((ring) => ({ axis: ring.axis, points: ring.points.map(([x, y]) => `${x * screen.width},${y * screen.height}`).join(" ") })),
);

// The gizmo's middle in pixels, null for none.
const gizmoMiddle = computed(() => (gizmo.value ? [gizmo.value.origin[0] * screen.width, gizmo.value.origin[1] * screen.height] : null));

// Each arrow in pixels: its shaft, its head and where its letter goes.
const gizmoArrows = computed(() => {
  if (!gizmo.value) return [];
  const pixels = ([x, y]) => [x * screen.width, y * screen.height];
  const origin = pixels(gizmo.value.origin);
  return GIZMO_AXES.filter((axis) => gizmo.value[axis]).map((axis) => {
    const tip = pixels(gizmo.value[axis]);
    const length = Math.hypot(tip[0] - origin[0], tip[1] - origin[1]);
    const along = length > 0 ? [(tip[0] - origin[0]) / length, (tip[1] - origin[1]) / length] : [0, 0];
    const across = [-along[1], along[0]];
    const neck = [tip[0] - along[0] * HEAD_LENGTH, tip[1] - along[1] * HEAD_LENGTH];
    const head = [tip, [neck[0] + across[0] * HEAD_HALF, neck[1] + across[1] * HEAD_HALF], [neck[0] - across[0] * HEAD_HALF, neck[1] - across[1] * HEAD_HALF]];
    return {
      axis,
      origin,
      neck: length > HEAD_LENGTH ? neck : tip,
      head: length > HEAD_LENGTH ? head.map((point) => point.join(",")).join(" ") : "",
      label: [tip[0] + along[0] * LABEL_GAP, tip[1] + along[1] * LABEL_GAP],
    };
  });
});

function onResize() {
  screen.width = window.innerWidth;
  screen.height = window.innerHeight;
}
const marking = computed(() => view.value?.tool === "Mark");
const choosing = computed(() => view.value?.tool === "Choose");
const editing = computed(() => building.value && (!!selected.value || pickedIds.value.length > 0));
// The tab last shown, kept while the page lives: architect mode opened again shows it, while it is still one of the tabs.
const shownCategory = computed({
  get: () => (view.value?.categories.includes(category.value) ? category.value : view.value?.categories[0]),
  set: (name) => (category.value = name),
});
const tabs = computed(() =>
  view.value.categories.map((name) => {
    const first = pieces.value.find((piece) => piece.category === name);
    return { id: name, label: t.value[`category.${name}`], medallion: (first && pictures[first.key]) || MEDALLIONS[name] || items };
  }),
);
const shownKit = computed(() => kit.value ?? view.value?.kits?.[0]?.key ?? null);
// How far each list of the catalogue was scrolled, by its tab (and its kit), so the catalogue opened again, or a tab
// shown again, is where it was left. A new search starts at the top.
const piecesList = useTemplateRef("piecesList");
const scrolls = new Map();
const listKey = computed(() => (shownCategory.value === KITS ? `${KITS}:${shownKit.value}` : shownCategory.value));
// The frames a list given back waits to grow tall enough to scroll as far as it was: until then its scrolls are not kept.
const RESTORE_FRAMES = 30;
let restoring = 0;
function keepScroll() {
  if (piecesList.value && !restoring) scrolls.set(listKey.value, piecesList.value.scrollTop);
}

function restoreScroll(key) {
  const wanted = scrolls.get(key) ?? 0;
  cancelAnimationFrame(restoring);
  restoring = 0;
  let frames = RESTORE_FRAMES;
  const step = () => {
    const list = piecesList.value;
    if (!list || listKey.value !== key) {
      restoring = 0;
      return;
    }
    list.scrollTop = wanted;
    frames -= 1;
    restoring = list.scrollTop < wanted && frames > 0 ? requestAnimationFrame(step) : 0;
  };
  step();
}
const shownPieces = computed(() =>
  pieces.value.filter(
    (piece) => piece.category === shownCategory.value && (shownCategory.value !== KITS || piece.kit === shownKit.value),
  ),
);
const picked = computed(() => {
  const key = selected.value;
  if (!key) return null;
  const piece = pieces.value.find((each) => each.key === key) ?? knownProps[key];
  if (piece) return piece;
  return key.startsWith(PROP_PREFIX) ? { key, name: key.slice(PROP_PREFIX.length) } : null;
});
const showingProps = computed(() => shownCategory.value === PROPS);
// The tabs that list the catalog's props a preset finds under their own pieces, and whether the one shown searches.
const presetTabs = computed(() => view.value?.presets ?? []);
const showingSearch = computed(() => showingProps.value || presetTabs.value.includes(shownCategory.value));
// The tab's own pieces with every word typed in their name.
const searchedPieces = computed(() => {
  const words = search.text.trim().toLowerCase().split(/\s+/).filter(Boolean);
  return shownPieces.value.filter((piece) => words.every((word) => piece.name.toLowerCase().includes(word)));
});
const group = computed(() => pickedIds.value.length > 1);
// Every picked piece blocks whoever walks into it: the Collision chip is pressed.
const pickedCollide = computed(() =>
  pickedIds.value.every((id) => plotPieces.value.find((piece) => piece.id === id)?.collides ?? true),
);

function setCollision() {
  refused.value = null;
  props.bridge.setCollision(!pickedCollide.value);
}

// A piece's name by its key: the drawer's, a prop's a search found, or the key itself.
function nameOf(key) {
  const piece = pieces.value.find((each) => each.key === key) ?? knownProps[key];
  if (piece) return piece.name;
  return key.startsWith(PROP_PREFIX) ? key.slice(PROP_PREFIX.length) : key;
}

const listRows = computed(() => {
  const words = listFilter.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
  return plotPieces.value
    .map((piece) => ({ id: piece.id, key: piece.key, name: nameOf(piece.key) }))
    .filter((row) => words.every((word) => row.name.toLowerCase().includes(word) || row.key.toLowerCase().includes(word)))
    .sort((one, other) => one.name.localeCompare(other.name) || one.id - other.id);
});
const boxStyle = computed(() => {
  if (!box.value) return null;
  const [x1, y1, x2, y2] = box.value;
  return {
    left: `${Math.min(x1, x2) * PERCENT}%`,
    top: `${Math.min(y1, y2) * PERCENT}%`,
    width: `${Math.abs(x2 - x1) * PERCENT}%`,
    height: `${Math.abs(y2 - y1) * PERCENT}%`,
  };
});
const moreProps = computed(() => found.value.props.length < found.value.total);
const foundText = computed(() => {
  if (!found.value.ready) return t.value.catalog_loading;
  if (searching.value && !found.value.props.length) return t.value.searching;
  if (!found.value.total) return t.value.nothing_found;
  return fill(t.value.found, { shown: found.value.props.length, total: found.value.total });
});
const hasMark = computed(() => marked.value.width > 0 && marked.value.depth > 0);

// Choosing and marking go by the mouse, and so does a piece picked or carried, the pieces open or a question asked. In the
// player's own view the game has the mouse and keys otherwise, to walk and look.
const needsInput = computed(
  () =>
    !view.value ||
    view.value.tool !== "Build" ||
    !!selected.value ||
    pickedIds.value.length > 0 ||
    catalogue.value ||
    listOpen.value ||
    homeOpen.value ||
    dragging.value ||
    !!removing.value,
);
const playing = computed(() => playerView.value && !needsInput.value);
const markTooBig = computed(() => Math.max(marked.value.width, marked.value.depth) > view.value.form.mostTiles);

const heading = computed(() => {
  if (view.value.plot?.isHome) return fill(t.value.home_title, { name: homeInterior.value?.name ?? view.value.plot.home });
  if (view.value.plot) return fill(t.value.plot, { id: view.value.plot.id });
  return choosing.value ? t.value.choose_title : t.value.new_plot;
});

const choices = computed(() =>
  (view.value?.plots ?? []).map((plot) => ({
    id: plot.id,
    pieces: plot.pieces,
    name: fill(t.value.plot, { id: plot.id }),
    facts: fill(t.value.choice_facts, {
      kind: t.value[`kind.${plot.kind}`],
      width: plot.width,
      depth: plot.depth,
      pieces: plot.pieces,
      metres: plot.metres,
    }),
  })),
);

const facts = computed(() => {
  const plot = view.value.plot;
  if (!plot) return null;
  const pieces = plot.mostPieces ? fill(t.value.pieces_of_most, { pieces: plot.pieces, most: plot.mostPieces }) : plot.pieces;
  if (plot.isHome) return fill(t.value.home_facts, { pieces });
  return fill(t.value.plot_facts, {
    kind: t.value[`kind.${plot.kind}`],
    width: plot.width,
    depth: plot.depth,
    height: plot.heightMetres,
    pieces: plot.mostPieces ? fill(t.value.pieces_of_most, { pieces: plot.pieces, most: plot.mostPieces }) : plot.pieces,
  });
});

// The plot's facts as short chips with an icon each.
const factChips = computed(() => {
  const plot = view.value.plot;
  if (!plot) return [];
  const pieces = { icon: ART.pieces, text: plot.mostPieces ? fill(t.value.fact_pieces_of_most, { pieces: plot.pieces, most: plot.mostPieces }) : String(plot.pieces) };
  if (plot.isHome) return [{ icon: ART.home, text: t.value.fact_home }, pieces];
  return [
    { icon: plot.kind === "Industrial" ? ART.tools : ART.home, text: t.value[`kind.${plot.kind}`] },
    { icon: ART.size, text: fill(t.value.fact_size, { width: plot.width, depth: plot.depth }) },
    { icon: ART.height, text: fill(t.value.fact_height, { height: plot.heightMetres }) },
    pieces,
  ];
});

const legend = computed(() =>
  legendOf({
    building: building.value,
    editing: editing.value,
    playerView: playerView.value,
    lookingAround: lookingAround.value,
    canTurnFront: staff.value && !isHome.value,
  }).map((entry) => ({ groups: keyGroups(entry.keys), text: t.value[`legend.${entry.text}`] })),
);

function mouseLabel(key) {
  return key.startsWith("mouse") ? t.value[`legend.${key.replace("-", "_")}`] : "";
}

const size = computed(() => {
  const metres = (tiles) => ((tiles * view.value.form.tileCentimetres) / CENTIMETRES_PER_METRE).toFixed(1);
  return fill(t.value.size, {
    width: marked.value.width,
    depth: marked.value.depth,
    metresWide: metres(marked.value.width),
    metresDeep: metres(marked.value.depth),
  });
});

// What the mouse carries first, then what the last change came to.
const status = computed(() => {
  if (fit.value !== NO_FIT) return { text: t.value[`fit.${fit.value}`], tone: fit.value === "Fits" ? "done" : "refused" };
  if (refused.value) return { text: t.value[`fit.${refused.value}`], tone: "refused" };
  if (answer.value) return { text: answer.value.text, tone: answer.value.done ? "done" : "refused" };
  if (choosing.value) return { text: t.value.choose_hint, tone: "" };
  return { text: marking.value ? t.value.mark_hint : t.value.build_hint, tone: "" };
});

function pointOf(event) {
  return [event.clientX / window.innerWidth, event.clientY / window.innerHeight];
}

function startDrag(piece, event) {
  drag = { piece };
  dragging.value = true;
  downAt = { x: event.clientX, y: event.clientY };
  carrying = false;
  refused.value = null;
  answer.value = null;
  lastPoint = pointOf(event);
  props.bridge.grab(...lastPoint, piece, !piece && !!event.ctrlKey, !piece && !!event.shiftKey);
  window.addEventListener("pointermove", onPointerMove);
  window.addEventListener("pointerup", onPointerUp);
}

function onPieceDown(piece, event) {
  if (event.button !== 0) return;
  event.preventDefault();
  catalogue.value = false;
  startDrag(piece.key, event);
}

function runSearch(first) {
  clearTimeout(searchTimer);
  ask += 1;
  searchedTab = shownCategory.value;
  if (first === 0) {
    cancelAnimationFrame(restoring);
    restoring = 0;
    scrolls.delete(listKey.value);
    if (piecesList.value) piecesList.value.scrollTop = 0;
  }
  searching.value = true;
  const kind = showingProps.value ? search.kind : "Any";
  props.bridge.search({ ask, tab: shownCategory.value, text: search.text.slice(0, PROP_SEARCH_MOST_LENGTH), kind, size: search.size, first });
}

function pickKind(kind) {
  search.kind = kind;
  runSearch(0);
}

function pickSize(size) {
  search.size = size;
  runSearch(0);
}

// Only the newest search counts: an answer to one typed over is left out.
function onFound(page) {
  if (page.ask !== ask) return;
  searching.value = false;
  for (const prop of page.props) knownProps[prop.key] = prop;
  const shown = page.first === 0 ? page.props : [...found.value.props, ...page.props];
  found.value = { ready: page.ready, total: page.total, props: shown };
}

const metres = (centimetres) => (centimetres / CENTIMETRES_PER_METRE).toFixed(1);

function propFacts(prop) {
  const [x, y, z] = prop.size;
  return fill(t.value.prop_facts, { editorId: prop.editorId, x: metres(x), y: metres(y), z: metres(z) });
}

// The catalog's own picture, or the game's drawing of the prop when the page could not load it.
function propPicture(prop) {
  return missingPictures.has(prop.key) ? pictures[prop.key] : prop.picture;
}

function pickStep(steps) {
  props.bridge.setStep(steps);
}

function pickSettle(value) {
  settle.value = value;
  props.bridge.setSettle(value);
}

function onWorldDown(event) {
  if (event.button === RIGHT_BUTTON) {
    startOrbit(event);
    return;
  }
  if (event.button !== 0) return;
  startDrag("", event);
}

function startOrbit(event) {
  event.preventDefault();
  orbitAt = { x: event.clientX, y: event.clientY };
  window.addEventListener("pointermove", onOrbitMove);
  window.addEventListener("pointerup", onOrbitUp);
}

// Sent at most once a frame, the pixels added up.
function onOrbitMove(event) {
  orbitBy.across += event.clientX - orbitAt.x;
  orbitBy.down += event.clientY - orbitAt.y;
  orbitAt = { x: event.clientX, y: event.clientY };
  if (orbitFrame) return;
  orbitFrame = requestAnimationFrame(() => {
    orbitFrame = 0;
    if (orbitBy.across || orbitBy.down) props.bridge.orbit(orbitBy.across, orbitBy.down);
    orbitBy = { across: 0, down: 0 };
  });
}

function onOrbitUp(event) {
  if (event.button === RIGHT_BUTTON) endOrbit();
}

function endOrbit() {
  orbitAt = null;
  window.removeEventListener("pointermove", onOrbitMove);
  window.removeEventListener("pointerup", onOrbitUp);
  if (orbitFrame) cancelAnimationFrame(orbitFrame);
  orbitFrame = 0;
  orbitBy = { across: 0, down: 0 };
}

function sendPan() {
  let forward = 0;
  let right = 0;
  for (const code of panning) {
    forward += PAN_KEYS[code][0];
    right += PAN_KEYS[code][1];
  }
  props.bridge.pan(forward, right);
}

function stopPan() {
  if (!panning.size) return;
  panning.clear();
  sendPan();
}

function onKeyup(event) {
  const code = readCode(event);
  if (code === "KeyZ") heightHeld = false;
  if (panning.delete(code)) sendPan();
}

function onBlur() {
  heightHeld = false;
  stopPan();
}

// At most once a frame, so a quick mouse does not flood the game.
function onPointerMove(event) {
  if (!carrying && Math.hypot(event.clientX - downAt.x, event.clientY - downAt.y) < DRAG_PIXELS) return;
  carrying = true;
  lastPoint = pointOf(event);
  if (frame) return;
  frame = requestAnimationFrame(() => {
    frame = 0;
    if (drag && lastPoint) props.bridge.point(...lastPoint);
  });
}

function onPointerUp(event) {
  endDrag();
  props.bridge.drop(...pointOf(event));
}

function endDrag() {
  drag = null;
  dragging.value = false;
  window.removeEventListener("pointermove", onPointerMove);
  window.removeEventListener("pointerup", onPointerUp);
  if (frame) cancelAnimationFrame(frame);
  frame = 0;
}

// Turns what the mouse carries, else brings the view nearer or further.
function onWheel(event) {
  event.preventDefault();
  if (!event.deltaY) return;
  if (building.value && drag && (drag.piece || carrying)) {
    const degrees = event.shiftKey ? FINE_TURN_DEGREES : turnStep.value;
    props.bridge.turn(event.deltaY > 0 ? degrees : -degrees);
    return;
  }
  props.bridge.zoom(event.deltaY > 0 ? 1 : -1);
}

function onContextMenu(event) {
  event.preventDefault();
}

function turn(sign, fine) {
  refused.value = null;
  props.bridge.turn(sign * (fine ? FINE_TURN_DEGREES : turnStep.value));
}

function raise(sign, fine) {
  refused.value = null;
  props.bridge.raise(sign * (fine ? FINE_RAISE_CENTIMETRES : heightStep.value));
}

function nudge(forward, right) {
  if (!editing.value) return;
  refused.value = null;
  props.bridge.nudge(forward, right);
}

function remove() {
  if (selected.value || pickedIds.value.length) props.bridge.remove();
}

// A row of the list: a click picks that piece alone, Ctrl+click adds it or takes it away, Shift+click picks every row
// from the one clicked before.
function pickRow(row, event) {
  let ids;
  if (event.shiftKey && listAnchor !== null) {
    const rows = listRows.value.map((each) => each.id);
    const [from, to] = [rows.indexOf(listAnchor), rows.indexOf(row.id)].sort((one, other) => one - other);
    ids = from < 0 ? [row.id] : [...new Set([...pickedIds.value, ...rows.slice(from, to + 1)])];
  } else if (event.ctrlKey) {
    ids = pickedIds.value.includes(row.id) ? pickedIds.value.filter((id) => id !== row.id) : [...pickedIds.value, row.id];
  } else {
    ids = [row.id];
  }
  listAnchor = row.id;
  props.bridge.pickPieces(ids);
}

function pickAllRows() {
  props.bridge.pickPieces(listRows.value.map((row) => row.id));
}

function toggleLookAround() {
  props.bridge.lookAround(!lookingAround.value);
}

function pickGizmoTool(tool) {
  gizmoTool.value = tool;
  props.bridge.setGizmoTool(tool);
}

function toggleGizmoTool() {
  pickGizmoTool(gizmoTool.value === "Move" ? "Turn" : "Move");
}

function pickGizmoSpace(space) {
  gizmoSpace.value = space;
  props.bridge.setGizmoSpace(space);
}

function toggleList() {
  hidden.value = false;
  listOpen.value = !listOpen.value;
  if (listOpen.value) {
    buildersOpen.value = false;
    homeOpen.value = false;
  }
}

function toggleBuilders() {
  hidden.value = false;
  buildersOpen.value = !buildersOpen.value;
  if (buildersOpen.value) {
    listOpen.value = false;
    homeOpen.value = false;
  }
}

function toggleHome() {
  hidden.value = false;
  homeOpen.value = !homeOpen.value;
  if (homeOpen.value) {
    listOpen.value = false;
    buildersOpen.value = false;
  }
}

function offerForSale() {
  if (!salePriceValid.value) return;
  props.bridge.offerForSale(true, Number(salePrice.value.trim()));
  salePrice.value = "";
}

function inviteBuilder() {
  if (!invitable.value) return;
  props.bridge.inviteBuilder(Number(inviteNumber.value.trim()));
  inviteNumber.value = "";
}

function copy() {
  if (!picked.value || group.value) return;
  copied.value = picked.value.name;
  props.bridge.copy();
  answer.value = { text: fill(t.value.copied, { name: copied.value }), done: true };
}

function paste() {
  if (!copied.value) return;
  refused.value = null;
  props.bridge.paste(...(hoverAt ?? [MIDDLE, MIDDLE]));
}

function duplicate() {
  if (!selected.value) return;
  refused.value = null;
  props.bridge.duplicate();
}

function snapToFloor() {
  if (!selected.value) return;
  refused.value = null;
  props.bridge.snapToFloor();
}

// The plot's front and its sign to the next side: the one marked, or the one built on with nothing picked.
function undo() {
  refused.value = null;
  answer.value = null;
  props.bridge.undo();
}

function turnFront() {
  if (building.value && selected.value) return;
  if (marking.value && !hasMark.value) return;
  refused.value = null;
  props.bridge.turnFront();
}

function breakApart() {
  if (!selected.value) return;
  refused.value = null;
  props.bridge.breakApart();
}

function onBreakRefused(why) {
  answer.value = { text: t.value[`break.${why}`], done: false };
}

function askRemove(plot) {
  removing.value = { id: plot.id, pieces: plot.pieces };
}

function removePlot() {
  if (!removing.value) return;
  answer.value = null;
  props.bridge.removePlot(removing.value.id);
  removing.value = null;
}

function choose(plot) {
  answer.value = null;
  props.bridge.choose(plot);
}

function newPlot() {
  answer.value = null;
  props.bridge.newPlot();
}

function onWorldHover(event) {
  hoverAt = pointOf(event);
  hover.value = hoverAt;
}

function deselect() {
  props.bridge.deselect();
}

function readWhole(value, low, high) {
  const text = String(value).trim();
  if (!/^\d+$/.test(text)) return null;
  const number = Number(text);
  return number >= low && number <= high ? number : null;
}

function savePlot() {
  if (saving.value || !hasMark.value) return;
  const limits = view.value.form;
  if (markTooBig.value) {
    problem.value = { field: "size", text: fill(t.value.too_big, { most: limits.mostTiles }) };
    return;
  }
  const price = readWhole(form.price, 0, limits.mostGold);
  const weeklyTax = readWhole(form.weeklyTax, 0, limits.mostGold);
  const height = readWhole(form.height, 1, limits.mostHeightMetres);
  const goldProblem = fill(t.value.gold_invalid, { most: limits.mostGold });
  if (price === null) {
    problem.value = { field: "price", text: goldProblem };
    return;
  }
  if (weeklyTax === null) {
    problem.value = { field: "weeklyTax", text: goldProblem };
    return;
  }
  if (height === null) {
    problem.value = { field: "height", text: fill(t.value.height_invalid, { most: limits.mostHeightMetres }) };
    return;
  }

  problem.value = null;
  answer.value = null;
  saving.value = true;
  const json = JSON.stringify({ kind: form.kind, price, weeklyTax, heightMetres: height });
  props.bridge.savePlot(json);
}

function clearPlot() {
  problem.value = null;
  props.bridge.clearPlot();
}

function leave() {
  if (view.value) props.bridge.leave();
}

function toggleCatalogue() {
  if (drag) return;
  hidden.value = false;
  catalogue.value = !catalogue.value;
}

function onState(next) {
  const opening = !view.value || next.tool !== view.value.tool;
  view.value = next;
  saving.value = false;
  if (!opening) return;

  lookingAround.value = false;
  catalogue.value = false;
  selected.value = "";
  marked.value = { width: 0, depth: 0 };
  problem.value = null;
  form.kind = next.form.kind;
  form.price = String(next.form.price);
  form.weeklyTax = String(next.form.weeklyTax);
  form.height = String(next.form.heightMetres);
}

function onAnswer(text, done) {
  saving.value = false;
  refused.value = null;
  answer.value = { text, done };
}

function onClosed() {
  endDrag();
  endOrbit();
  panning.clear();
  view.value = null;
  playerView.value = false;
  hidden.value = false;
  answer.value = null;
  refused.value = null;
  fit.value = NO_FIT;
  selected.value = "";
  // The game draws no gizmo, box or pick any more: a page opened again must not show the last ones
  gizmo.value = null;
  box.value = null;
  pickedIds.value = [];
  plotPieces.value = [];
  listOpen.value = false;
  homeOpen.value = false;
}

function onPlayerView(value) {
  endDrag();
  endOrbit();
  stopPan();
  playerView.value = value;
}

// Esc lets go of one thing at a time: what the mouse carries, the catalogue, the piece picked, the plot marked, then the
// mode.
function onEscape() {
  if (removing.value) {
    removing.value = null;
  } else if (drag) {
    endDrag();
    props.bridge.cancel();
  } else if (catalogue.value && building.value) {
    catalogue.value = false;
  } else if (listOpen.value) {
    listOpen.value = false;
  } else if (homeOpen.value) {
    homeOpen.value = false;
  } else if (selected.value || pickedIds.value.length) {
    deselect();
  } else if (marking.value && hasMark.value) {
    clearPlot();
  } else {
    leave();
  }
}

const KEYS = {
  KeyQ: (event) => turn(-1, event.shiftKey),
  KeyE: (event) => turn(1, event.shiftKey),
  KeyF: () => snapToFloor(),
  KeyR: () => staff.value && turnFront(),
  KeyX: () => deselect(),
  KeyG: () => props.bridge.step(),
  ArrowUp: (event) => (event.shiftKey ? raise(1, false) : nudge(1, 0)),
  ArrowDown: (event) => (event.shiftKey ? raise(-1, false) : nudge(-1, 0)),
  ArrowLeft: () => nudge(0, -1),
  ArrowRight: () => nudge(0, 1),
  KeyC: () => toggleCatalogue(),
  KeyP: () => toggleList(),
  KeyV: () => toggleLookAround(),
  KeyT: () => toggleGizmoTool(),
};

// With Ctrl, while building.
const CONTROL_KEYS = {
  KeyZ: () => undo(),
  KeyC: () => copy(),
  KeyV: () => paste(),
  KeyD: () => duplicate(),
};

// A picked piece: a step a press, and with Z held W and S raise and lower it.
function moveByKey(code, event) {
  const [forward, right] = PAN_KEYS[code];
  if (heightHeld) {
    if (forward) raise(forward, event.shiftKey);
    return;
  }
  nudge(forward, right);
}

function onKeydown(event) {
  if (!view.value || isComposing(event)) return;
  if (event.key === "Escape") {
    event.preventDefault();
    onEscape();
    return;
  }
  // A field of the plot's form keeps its letters and its Delete.
  if (event.target?.tagName === "INPUT") return;
  const code = readCode(event);
  if (event.ctrlKey) {
    const act = building.value ? CONTROL_KEYS[code] : null;
    if (act) {
      event.preventDefault();
      // A held Ctrl+Z takes back one change, not as many as the key repeats
      if (!event.repeat) act();
    }
    return;
  }
  if (code === "KeyZ") {
    event.preventDefault();
    heightHeld = true;
    return;
  }
  if (code === "KeyL") {
    event.preventDefault();
    if (!event.repeat) hidden.value = !hidden.value;
    return;
  }
  if (PAN_KEYS[code]) {
    event.preventDefault();
    if (editing.value) {
      moveByKey(code, event);
      return;
    }
    if (!panning.has(code)) {
      panning.add(code);
      sendPan();
    }
    return;
  }
  if (isHeldPress(event) && event.key === "Delete") return;

  if (event.key === "Delete") {
    event.preventDefault();
    remove();
    return;
  }
  if (marking.value && code === "KeyR") {
    event.preventDefault();
    turnFront();
    return;
  }
  const act = building.value ? KEYS[code] : null;
  if (act) {
    event.preventDefault();
    act(event);
  }
}

watch(
  () => {
    if (!view.value || !catalogue.value || !building.value) return [];
    const missing = found.value.props.filter((prop) => missingPictures.has(prop.key)).map((prop) => prop.key);
    if (showingProps.value) return missing;
    if (showingSearch.value) return [...searchedPieces.value.map((piece) => piece.key), ...missing];
    return shownPieces.value.map((piece) => piece.key);
  },
  (shown) => {
    if (shown.length) props.bridge.showing(shown);
  },
);

watch(
  () => (building.value && catalogue.value ? listKey.value : null),
  async (key) => {
    if (!key) return;
    await nextTick();
    restoreScroll(key);
  },
  { flush: "post" },
);

// A tab that searches the catalog searches as it shows, the words typed for another tab left behind, and again as the
// words change.
watch(
  () => (building.value && catalogue.value && showingSearch.value ? shownCategory.value : null),
  (tab) => {
    if (!tab || tab === searchedTab) return;
    found.value = { ready: true, total: 0, props: [] };
    if (search.text) {
      quietText = true;
      search.text = "";
    }
    runSearch(0);
  },
);
watch(
  () => search.text,
  () => {
    if (quietText) {
      quietText = false;
      return;
    }
    clearTimeout(searchTimer);
    searchTimer = setTimeout(() => runSearch(0), SEARCH_DELAY_MS);
  },
);

// The gizmo's height snaps to the step the panel picks.
watch(heightStep, (centimetres) => props.bridge.setHeight(centimetres));
watch(needsInput, (wants) => props.bridge.wantInput(wants), { immediate: true });
watch(
  [isHome, shellPercent],
  ([home, percent]) => {
    if (home) props.bridge.setShellOpacity(percent);
  },
  { immediate: true },
);

onMounted(() => {
  props.bridge.onState(onState);
  props.bridge.onPieces((part, first) => {
    const known = new Set(first ? [] : pieces.value.map((piece) => piece.key));
    pieces.value = [...(first ? [] : pieces.value), ...part.filter((piece) => !known.has(piece.key))];
  });
  props.bridge.onFound(onFound);
  props.bridge.onPlotPieces((list) => (plotPieces.value = list));
  props.bridge.onPicked((ids) => (pickedIds.value = ids));
  props.bridge.onBox((value) => (box.value = value));
  props.bridge.onAnswer(onAnswer);
  props.bridge.onClosed(onClosed);
  props.bridge.onPlayerView(onPlayerView);
  props.bridge.onLooksAround((looking) => (lookingAround.value = looking));
  props.bridge.onOpenCatalogue(() => {
    hidden.value = false;
    catalogue.value = true;
  });
  props.bridge.onToggleHidden(() => (hidden.value = !hidden.value));
  props.bridge.onFit((value) => (fit.value = value));
  props.bridge.onRefused((value) => (refused.value = value));
  props.bridge.onSelected((key) => {
    selected.value = key;
    // The keys that moved the view move the piece now
    if (key) stopPan();
  });
  props.bridge.onMarked((width, depth) => {
    marked.value = { width, depth };
    if (!width) saving.value = false;
  });
  props.bridge.onStep((value) => (step.value = value));
  props.bridge.onPicture((key, picture) => (pictures[key] = picture));
  props.bridge.onBreakRefused(onBreakRefused);
  props.bridge.onGizmo((value) => (gizmo.value = value));
  window.addEventListener("resize", onResize);
  window.addEventListener("keydown", onKeydown);
  window.addEventListener("keyup", onKeyup);
  window.addEventListener("blur", onBlur);
  props.bridge.signalReady();
  props.bridge.setHeight(heightStep.value);
  props.bridge.setGizmoSpace(gizmoSpace.value);
  props.bridge.setGizmoTool(gizmoTool.value);
});

onUnmounted(() => {
  panelWatch?.disconnect();
  window.removeEventListener("resize", onResize);
  window.removeEventListener("keydown", onKeydown);
  window.removeEventListener("keyup", onKeyup);
  window.removeEventListener("blur", onBlur);
  endDrag();
  endOrbit();
  clearTimeout(searchTimer);
});
</script>

<template>
  <div v-if="view" class="architect" :data-tool="view.tool" :data-player-view="playerView || null" :data-playing="playing || null" :data-hidden="hidden || null">
    <div
      class="architect__world"
      data-world
      @pointerdown="onWorldDown"
      @pointermove="onWorldHover"
      @wheel="onWheel"
      @contextmenu="onContextMenu"
    />

    <template v-if="!hidden">
    <svg v-if="gizmoArrows.length || gizmoRings.length" class="architect__gizmo" data-gizmo aria-hidden="true">
      <g v-for="ring in gizmoRings" :key="ring.axis" :class="['architect__ring', `architect__arrow--${ring.axis}`, { 'is-hot': hotRing === ring.axis }]" :data-ring="ring.axis">
        <polygon class="architect__ring-edge" :points="ring.points" />
        <polygon class="architect__ring-line" :points="ring.points" />
      </g>
      <g v-for="arrow in gizmoArrows" :key="arrow.axis" :class="['architect__arrow', `architect__arrow--${arrow.axis}`, { 'is-hot': hotAxis === arrow.axis }]" :data-axis="arrow.axis">
        <line class="architect__shaft-edge" :x1="arrow.origin[0]" :y1="arrow.origin[1]" :x2="arrow.neck[0]" :y2="arrow.neck[1]" />
        <line class="architect__shaft" :x1="arrow.origin[0]" :y1="arrow.origin[1]" :x2="arrow.neck[0]" :y2="arrow.neck[1]" />
        <polygon v-if="arrow.head" class="architect__head" :points="arrow.head" />
        <text class="architect__axis-label" :x="arrow.label[0]" :y="arrow.label[1]">{{ arrow.axis.toUpperCase() }}</text>
      </g>
      <circle class="architect__gizmo-middle" :cx="gizmoMiddle[0]" :cy="gizmoMiddle[1]" r="5" />
    </svg>

    <div v-if="boxStyle" class="architect__box" :style="boxStyle" data-box aria-hidden="true" />

    <header ref="bar" class="architect__bar architect__sheet">
      <img class="architect__crest" :src="ART.architect" alt="">
      <div class="architect__heading">
        <h1 class="architect__title">{{ t.title }}: {{ heading }}</h1>
        <ul v-if="facts" class="architect__facts" :aria-label="facts" data-facts>
          <li v-for="chip in factChips" :key="chip.icon + chip.text" class="architect__fact" aria-hidden="true">
            <img class="architect__fact-icon" :src="chip.icon" alt="">{{ chip.text }}
          </li>
        </ul>
        <ul v-if="building && pays && materials.length" class="architect__facts architect__materials" :aria-label="materialsLabel" data-materials>
          <li v-for="material in materials" :key="material.key" class="architect__fact" :title="material.name" :data-material="material.key" aria-hidden="true">
            <span v-if="materialIcon(material.key)" class="architect__material-icon" :style="materialIcon(material.key)" />{{ fill(t.material_amount, { count: material.count, name: material.name }) }}
          </li>
        </ul>
      </div>
      <nav class="architect__tools" :aria-label="t.tools_label">
        <button v-if="building" type="button" class="architect__tool" data-action="catalogue" :aria-expanded="catalogue" @click="toggleCatalogue">
          <img :src="ART.pieces" alt=""><span>{{ t.pieces }}</span><RpKey name="C" />
        </button>
        <button v-if="building" type="button" class="architect__tool" data-action="plot-list" :aria-expanded="listOpen" @click="toggleList">
          <img :src="ART['on-plot']" alt=""><span>{{ t.on_plot }}</span><RpKey name="P" />
        </button>
        <button v-if="building && owner" type="button" class="architect__tool" data-action="builders" :aria-expanded="buildersOpen" @click="toggleBuilders">
          <img :src="ART.builders" alt=""><span>{{ t.builders }}</span>
        </button>
        <button v-if="building && !isHome && (owner || staff)" type="button" class="architect__tool" data-action="home" :aria-expanded="homeOpen" @click="toggleHome">
          <img :src="ART.home" alt=""><span>{{ t.home }}</span>
        </button>
        <button v-if="building && !playerView" type="button" class="architect__tool" data-action="look-around" :aria-pressed="lookingAround" @click="toggleLookAround">
          <img :src="ART.look" alt=""><span>{{ t.look_around }}</span><RpKey name="V" />
        </button>
        <button v-if="choosing && staff" type="button" class="architect__tool" data-action="new-plot" @click="newPlot">
          <img :src="ART.architect" alt=""><span>{{ t.new_plot_button }}</span>
        </button>
        <button v-else-if="!isHome" type="button" class="architect__tool" data-action="plots" @click="choose(0)">
          <img :src="ART.plots" alt=""><span>{{ t.plots }}</span>
        </button>
        <button type="button" class="architect__tool" data-action="leave" @click="leave">
          <img :src="ART.leave" alt=""><span>{{ t.close }}</span><RpKey name="Esc" />
        </button>
      </nav>
      <p class="architect__status" :class="status.tone && `architect__status--${status.tone}`" role="status" data-status>{{ status.text }}</p>
      <ul class="architect__legend" :aria-label="t.legend_label" data-keys>
        <li v-for="entry in legend" :key="entry.text" class="architect__legend-entry">
          <span class="architect__legend-keys">
            <template v-for="(group, groupIndex) in entry.groups" :key="groupIndex">
              <template v-for="(key, keyIndex) in group" :key="key">
                <span v-if="keyIndex" class="architect__plus" aria-hidden="true">+</span>
                <RpKey :name="key" :label="mouseLabel(key)" />
              </template>
            </template>
          </span>
          <span class="architect__legend-text">{{ entry.text }}</span>
        </li>
      </ul>
    </header>

    <span v-if="playing" class="architect__crosshair" aria-hidden="true" data-crosshair />

    <aside v-if="choosing && !playing" ref="side" :style="panelStyle" class="architect__panel architect__sheet architect__choices-panel" :aria-label="t.choose_title" data-choices>
      <div ref="sideBody" class="architect__panel-body">
        <p class="architect__setting-name architect__sheet-title">{{ t.plots_near }}</p>
        <ul v-if="choices.length" class="architect__plot-list">
          <li v-for="choice in choices" :key="choice.id" class="architect__plot-choice">
            <div>
              <p class="architect__plot-name">{{ choice.name }}</p>
              <p class="architect__plot-facts">{{ choice.facts }}</p>
            </div>
            <div class="architect__choice-acts">
              <RpButton :data-choose="choice.id" :aria-label="fill(t.build_on, { plot: choice.name })" @click="choose(choice.id)">{{ t.build }}</RpButton>
              <RpButton v-if="staff" :data-remove="choice.id" :aria-label="fill(t.remove_named, { plot: choice.name })" @click="askRemove(choice)">
                {{ t.remove }}
              </RpButton>
            </div>
          </li>
        </ul>
        <p v-else class="architect__plot-facts" data-no-plots>{{ t.no_plots }}</p>
      </div>
    </aside>

    <aside v-if="building && !playing" ref="side" :style="panelStyle" class="architect__panel architect__sheet" :aria-label="t.panel" data-panel>
        <p class="architect__sheet-title" aria-hidden="true">{{ t.panel }}</p>
        <div ref="sideBody" class="architect__panel-body">
          <div class="architect__setting" role="group" :aria-label="t.grid_label">
            <p class="architect__setting-name">{{ t.grid_label }} <RpKey name="G" /></p>
            <div class="architect__choices">
              <RpChip v-for="each in STEPS" :key="each" :pressed="step === each" :data-step="each" @click="pickStep(each)">
                {{ t[`grid_${each}`] }}
              </RpChip>
            </div>
          </div>
          <div class="architect__setting" role="group" :aria-label="t.turn_label">
            <p class="architect__setting-name">{{ t.turn_label }}</p>
            <div class="architect__choices">
              <RpChip v-for="each in TURNS" :key="each" :pressed="turnStep === each" :data-turn="each" @click="turnStep = each">
                {{ fill(t.degrees, { degrees: each }) }}
              </RpChip>
            </div>
          </div>
          <div class="architect__setting" role="group" :aria-label="t.height_label">
            <p class="architect__setting-name">{{ t.height_label }}</p>
            <div class="architect__choices">
              <RpChip v-for="each in HEIGHTS" :key="each" :pressed="heightStep === each" :data-height="each" @click="heightStep = each">
                {{ fill(t.centimetres, { centimetres: each }) }}
              </RpChip>
            </div>
          </div>
          <div class="architect__setting" role="group" :aria-label="t.plot_label">
            <p class="architect__setting-name">{{ t.plot_label }}</p>
            <div class="architect__choices">
              <RpButton class="architect__keyed" data-action="undo" @click="undo"><img :src="ART.undo" alt="">{{ t.undo }}<RpKey name="Ctrl+Z" /></RpButton>
              <RpButton v-if="staff && !isHome" class="architect__keyed" data-action="turn-front" :disabled="!!selected" @click="turnFront">{{ t.turn_front }}<RpKey name="R" /></RpButton>
              <RpButton v-if="staff && !isHome" data-action="remove-plot" @click="askRemove(view.plot)">{{ t.remove_plot }}</RpButton>
            </div>
          </div>
          <div v-if="isHome" class="architect__setting" role="group" :aria-label="t.shell_label">
            <p class="architect__setting-name">{{ fill(t.shell_value, { percent: shellPercent }) }}</p>
            <input v-model.number="shellPercent" class="architect__range" type="range" min="0" max="100" step="5" :aria-label="t.shell_label" data-shell-opacity />
          </div>
          <div class="architect__setting" role="group" :aria-label="t.gizmo_tool_label">
            <p class="architect__setting-name">{{ t.gizmo_tool_label }} <RpKey name="T" /></p>
            <div class="architect__choices">
              <RpChip v-for="each in GIZMO_TOOLS" :key="each" :pressed="gizmoTool === each" :data-gizmo-tool="each" @click="pickGizmoTool(each)">
                {{ t[`gizmo_tool.${each}`] }}
              </RpChip>
            </div>
          </div>
          <div class="architect__setting" role="group" :aria-label="t.gizmo_label">
            <p class="architect__setting-name">{{ t.gizmo_label }}</p>
            <div class="architect__choices">
              <RpChip v-for="each in GIZMO_SPACES" :key="each" :pressed="gizmoSpace === each" :data-gizmo-space="each" @click="pickGizmoSpace(each)">
                {{ t[`gizmo.${each}`] }}
              </RpChip>
            </div>
          </div>
          <div class="architect__setting" role="group" :aria-label="t.stand_label">
            <p class="architect__setting-name">{{ t.stand_label }}</p>
            <div class="architect__choices">
              <RpChip :pressed="settle" data-settle="under" @click="pickSettle(true)">{{ t.stand_under }}</RpChip>
              <RpChip :pressed="!settle" data-settle="ground" @click="pickSettle(false)">{{ t.stand_ground }}</RpChip>
            </div>
          </div>
        </div>
    </aside>

    <aside v-if="building && listOpen && !playing" class="architect__list-panel architect__sheet" :style="listStyle" :aria-label="t.list_title" data-plot-list>
      <p class="architect__setting-name architect__sheet-title">{{ fill(t.list_title_count, { count: plotPieces.length }) }}</p>
      <RpField v-model="listFilter" :label="t.list_filter" data-field="list-filter" />
      <ul v-if="listRows.length" class="architect__list" :aria-label="t.list_title">
        <li v-for="row in listRows" :key="row.id">
          <button
            type="button"
            class="architect__list-row"
            :aria-pressed="pickedIds.includes(row.id)"
            :data-list-piece="row.id"
            @click="pickRow(row, $event)"
            @dblclick="props.bridge.showPiece(row.id)"
          >
            <span class="architect__list-name">{{ row.name }}</span>
            <span class="architect__list-id">#{{ row.id }}</span>
          </button>
        </li>
      </ul>
      <p v-else class="architect__plot-facts" data-list-empty>{{ plotPieces.length ? t.list_nothing : t.list_empty }}</p>
      <p class="architect__list-hint">{{ t.list_hint }}</p>
      <RpButton v-if="listRows.length > 1" data-action="pick-all" @click="pickAllRows">{{ fill(t.pick_all, { count: listRows.length }) }}</RpButton>
    </aside>

    <aside v-if="building && homeOpen && !isHome && !playing" class="architect__list-panel architect__sheet" :style="listStyle" :aria-label="t.home_choose" data-home>
      <p class="architect__setting-name architect__sheet-title">{{ t.home_choose }}</p>
      <p class="architect__plot-facts" data-home-current>{{ homeInterior ? fill(t.home_current, { name: homeInterior.name }) : t.home_none }}</p>
      <ul class="architect__interiors" :aria-label="t.home_choose">
        <li v-for="interior in view.interiors" :key="interior.key">
          <button
            type="button"
            class="architect__interior"
            :aria-pressed="view.plot.home === interior.key"
            :data-interior="interior.key"
            @click="props.bridge.chooseHome(interior.key)"
          >
            <span class="architect__interior-picture" aria-hidden="true">{{ interior.name.charAt(0) }}</span>
            <span class="architect__list-name">{{ interior.name }}</span>
          </button>
        </li>
      </ul>
      <p class="architect__list-hint">{{ t.home_hint }}</p>
    </aside>

    <aside v-if="building && owner && buildersOpen && !playing" class="architect__list-panel architect__list-panel--scroll architect__sheet" :style="listStyle" :aria-label="t.builders_title" data-builders>
      <p class="architect__setting-name architect__sheet-title">{{ t.builders_title }}</p>
      <ul v-if="view.plot.builders.length" class="architect__list" :aria-label="t.builders_title">
        <li v-for="builder in view.plot.builders" :key="builder.character" class="architect__list-row architect__builder" :data-builder="builder.character">
          <span class="architect__list-name">{{ builder.name }}</span>
          <RpButton
            :data-remove-builder="builder.character"
            :aria-label="fill(t.builder_remove_named, { name: builder.name })"
            @click="props.bridge.removeBuilder(builder.character)"
          >
            {{ t.builder_remove }}
          </RpButton>
        </li>
      </ul>
      <p v-else class="architect__plot-facts" data-builders-empty>{{ t.builders_none }}</p>
      <form class="architect__invite" novalidate @submit.prevent="inviteBuilder">
        <RpField v-model="inviteNumber" :label="t.invite_number" inputmode="numeric" data-field="invite-number" />
        <RpButton type="submit" data-action="invite-builder" :disabled="!invitable">{{ t.invite }}</RpButton>
      </form>
      <RpChip
        :pressed="view.plot.sharedWithFaction"
        :disabled="!view.plot.hasFaction && !view.plot.sharedWithFaction"
        data-action="share-faction"
        @click="props.bridge.shareWithFaction(!view.plot.sharedWithFaction)"
      >
        {{ t.share }}
      </RpChip>
      <p class="architect__list-hint">{{ view.plot.hasFaction || view.plot.sharedWithFaction ? t.share_hint : t.share_no_faction }}</p>
      <p class="architect__setting-name architect__sheet-title">{{ t.sale_title }}</p>
      <template v-if="view.plot.forSale">
        <p class="architect__plot-facts" data-sale-offered>{{ fill(t.sale_offered, { price: view.plot.salePrice }) }}</p>
        <RpButton data-action="withdraw-sale" @click="props.bridge.offerForSale(false, 0)">{{ t.sale_withdraw }}</RpButton>
      </template>
      <form v-else class="architect__invite" novalidate data-sale @submit.prevent="offerForSale">
        <RpField v-model="salePrice" :label="t.sale_price" inputmode="numeric" data-field="sale-price" />
        <RpButton type="submit" data-action="offer-sale" :disabled="!salePriceValid">{{ t.sale_offer }}</RpButton>
      </form>
      <p class="architect__list-hint">{{ t.sale_hint }}</p>
    </aside>

    <section v-if="building && group" class="architect__picked architect__sheet" :aria-label="fill(t.picked_many, { count: pickedIds.length })" data-picked data-group>
      <p class="architect__picked-name architect__sheet-title">{{ fill(t.picked_many, { count: pickedIds.length }) }}</p>
      <div class="architect__arrows" role="group" :aria-label="t.move_label">
        <RpButton class="architect__arrow architect__arrow--up" :aria-label="t.move_forward" data-action="move-forward" @click="nudge(1, 0)">&#9650;</RpButton>
        <RpButton class="architect__arrow architect__arrow--left" :aria-label="t.move_left" data-action="move-left" @click="nudge(0, -1)">&#9664;</RpButton>
        <RpButton class="architect__arrow architect__arrow--right" :aria-label="t.move_right" data-action="move-right" @click="nudge(0, 1)">&#9654;</RpButton>
        <RpButton class="architect__arrow architect__arrow--down" :aria-label="t.move_back" data-action="move-back" @click="nudge(-1, 0)">&#9660;</RpButton>
      </div>
      <div class="architect__picked-acts">
        <RpButton class="architect__keyed" data-action="turn-left" @click="turn(-1, false)">{{ t.turn_left }}<RpKey name="Q" /></RpButton>
        <RpButton class="architect__keyed" data-action="turn-right" @click="turn(1, false)">{{ t.turn_right }}<RpKey name="E" /></RpButton>
        <RpButton class="architect__keyed" data-action="raise" @click="raise(1, false)">{{ t.raise }}<RpKey name="Z+W" /></RpButton>
        <RpButton class="architect__keyed" data-action="lower" @click="raise(-1, false)">{{ t.lower }}<RpKey name="Z+S" /></RpButton>
        <RpChip :pressed="pickedCollide" data-action="collision" @click="setCollision">{{ t.collision }}</RpChip>
        <RpButton data-action="remove" @click="remove">{{ fill(t.remove_many, { count: pickedIds.length }) }}</RpButton>
        <RpButton variant="primary" class="architect__keyed" data-action="done" @click="deselect">{{ t.done }}<RpKey name="X" /></RpButton>
      </div>
    </section>

    <section v-else-if="building && picked" class="architect__picked architect__sheet" :aria-label="fill(t.picked, { name: picked.name })" data-picked>
      <p class="architect__picked-name architect__sheet-title">{{ fill(t.picked, { name: picked.name }) }}</p>
      <div class="architect__arrows" role="group" :aria-label="t.move_label">
        <RpButton class="architect__arrow architect__arrow--up" :aria-label="t.move_forward" data-action="move-forward" @click="nudge(1, 0)">&#9650;</RpButton>
        <RpButton class="architect__arrow architect__arrow--left" :aria-label="t.move_left" data-action="move-left" @click="nudge(0, -1)">&#9664;</RpButton>
        <RpButton class="architect__arrow architect__arrow--right" :aria-label="t.move_right" data-action="move-right" @click="nudge(0, 1)">&#9654;</RpButton>
        <RpButton class="architect__arrow architect__arrow--down" :aria-label="t.move_back" data-action="move-back" @click="nudge(-1, 0)">&#9660;</RpButton>
      </div>
      <div class="architect__picked-acts">
        <RpButton class="architect__keyed" data-action="turn-left" @click="turn(-1, false)">{{ t.turn_left }}<RpKey name="Q" /></RpButton>
        <RpButton class="architect__keyed" data-action="turn-right" @click="turn(1, false)">{{ t.turn_right }}<RpKey name="E" /></RpButton>
        <RpButton class="architect__keyed" data-action="raise" @click="raise(1, false)">{{ t.raise }}<RpKey name="Z+W" /></RpButton>
        <RpButton class="architect__keyed" data-action="lower" @click="raise(-1, false)">{{ t.lower }}<RpKey name="Z+S" /></RpButton>
        <RpButton class="architect__keyed" data-action="snap" @click="snapToFloor">{{ t.snap_to_floor }}<RpKey name="F" /></RpButton>
        <RpButton class="architect__keyed" data-action="duplicate" @click="duplicate">{{ t.duplicate }}<RpKey name="Ctrl+D" /></RpButton>
        <RpButton data-action="break-apart" @click="breakApart">{{ t.break_apart }}</RpButton>
        <RpChip :pressed="pickedCollide" data-action="collision" @click="setCollision">{{ t.collision }}</RpChip>
        <RpButton class="architect__keyed" data-action="remove" @click="remove">{{ t.remove }}<RpKey name="Del" /></RpButton>
        <RpButton variant="primary" class="architect__keyed" data-action="done" @click="deselect">{{ t.done }}<RpKey name="X" /></RpButton>
      </div>
    </section>

    <div v-if="building && catalogue" class="architect__catalogue" data-catalogue>
      <RpPanel class="architect__catalogue-panel" :title="t.drawer">
        <RpTabs v-model="shownCategory" :tabs="tabs" :label="t.drawer" :controls="panelId" />
        <div v-if="shownCategory === KITS" class="architect__kits" role="group" :aria-label="t.kit_label" data-kits>
          <RpChip v-for="each in view.kits" :key="each.key" :pressed="shownKit === each.key" :data-kit="each.key" @click="kit = each.key">
            {{ each.name }}
          </RpChip>
        </div>
        <div v-if="showingSearch" class="architect__search" data-search>
          <RpField v-model="search.text" :label="t.search_label" :maxlength="PROP_SEARCH_MOST_LENGTH" data-field="search" />
          <div v-if="showingProps" class="architect__search-chips" role="group" :aria-label="t.kind_label">
            <RpChip v-for="each in PROP_KINDS" :key="each" :pressed="search.kind === each" :data-prop-kind="each" @click="pickKind(each)">
              {{ t[`prop_kind.${each}`] }}
            </RpChip>
          </div>
          <div class="architect__search-chips" role="group" :aria-label="t.size_label">
            <RpChip v-for="each in PROP_SIZES" :key="each" :pressed="search.size === each" :data-prop-size="each" @click="pickSize(each)">
              {{ t[`prop_size.${each}`] }}
            </RpChip>
          </div>
          <p class="architect__found" aria-live="polite" data-found>{{ foundText }}</p>
        </div>
        <ul v-if="showingSearch" ref="piecesList" :id="panelId" class="architect__pieces" role="tabpanel" :aria-labelledby="makeTabId(panelId, shownCategory)" data-props @scroll.passive="keepScroll">
          <template v-if="!showingProps">
            <li v-for="piece in searchedPieces" :key="piece.key">
              <button type="button" class="architect__piece" :data-piece="piece.key" @pointerdown="onPieceDown(piece, $event)">
                <img v-if="pictures[piece.key]" class="architect__picture" :src="pictures[piece.key]" alt="">
                <span v-else class="architect__picture architect__picture--waiting" />
                <span class="architect__piece-name">{{ piece.name }}</span>
                <span class="architect__piece-use">{{ t[`use.${piece.use}`] }}</span>
                <span v-if="costOf(piece).length" class="architect__piece-cost" :class="{ 'architect__piece-cost--short': !affords(piece) }" :aria-label="costLabel(piece)" data-cost>
                  <span v-for="amount in costOf(piece)" :key="amount.material" class="architect__cost" :class="{ 'architect__cost--short': heldOf(amount.material) < amount.count }" aria-hidden="true">
                    <span v-if="materialIcon(amount.material)" class="architect__material-icon architect__material-icon--small" :style="materialIcon(amount.material)" />{{ fill(t.material_amount, { count: amount.count, name: materialName(amount.material) }) }}
                  </span>
                </span>
              </button>
            </li>
            <li v-if="found.props.length" class="architect__shelf" data-from-catalog>{{ t.from_catalog }}</li>
          </template>
          <li v-for="prop in found.props" :key="prop.key">
            <button type="button" class="architect__piece" :data-piece="prop.key" :title="prop.description" @pointerdown="onPieceDown(prop, $event)">
              <img v-if="propPicture(prop)" class="architect__picture" :src="propPicture(prop)" alt="" @error="missingPictures.add(prop.key)">
              <span v-else class="architect__picture architect__picture--waiting" />
              <span class="architect__piece-name">{{ prop.name }}</span>
              <span class="architect__piece-use">{{ propFacts(prop) }}</span>
              <span v-if="costOf(prop).length" class="architect__piece-cost" :class="{ 'architect__piece-cost--short': !affords(prop) }" :aria-label="costLabel(prop)" data-cost>
                <span v-for="amount in costOf(prop)" :key="amount.material" class="architect__cost" :class="{ 'architect__cost--short': heldOf(amount.material) < amount.count }" aria-hidden="true">
                  <span v-if="materialIcon(amount.material)" class="architect__material-icon architect__material-icon--small" :style="materialIcon(amount.material)" />{{ fill(t.material_amount, { count: amount.count, name: materialName(amount.material) }) }}
                </span>
              </span>
            </button>
          </li>
          <li v-if="moreProps" class="architect__more">
            <RpButton data-action="more" :disabled="searching" @click="runSearch(found.props.length)">{{ t.more }}</RpButton>
          </li>
        </ul>
        <ul v-else ref="piecesList" :id="panelId" class="architect__pieces" role="tabpanel" :aria-labelledby="makeTabId(panelId, shownCategory)" @scroll.passive="keepScroll">
          <li v-for="piece in shownPieces" :key="piece.key">
            <button type="button" class="architect__piece" :data-piece="piece.key" @pointerdown="onPieceDown(piece, $event)">
              <img v-if="pictures[piece.key]" class="architect__picture" :src="pictures[piece.key]" alt="">
              <span v-else class="architect__picture architect__picture--waiting" />
              <span class="architect__piece-name">{{ piece.name }}</span>
              <span class="architect__piece-use">{{ t[`use.${piece.use}`] }}</span>
              <span v-if="costOf(piece).length" class="architect__piece-cost" :class="{ 'architect__piece-cost--short': !affords(piece) }" :aria-label="costLabel(piece)" data-cost>
                <span v-for="amount in costOf(piece)" :key="amount.material" class="architect__cost" :class="{ 'architect__cost--short': heldOf(amount.material) < amount.count }" aria-hidden="true">
                  <span v-if="materialIcon(amount.material)" class="architect__material-icon architect__material-icon--small" :style="materialIcon(amount.material)" />{{ fill(t.material_amount, { count: amount.count, name: materialName(amount.material) }) }}
                </span>
              </span>
            </button>
          </li>
        </ul>
        <div class="architect__catalogue-foot">
          <p class="architect__catalogue-hint">{{ showingSearch ? t.catalog_credit : t.catalogue_hint }}</p>
          <RpButton data-action="close-catalogue" @click="toggleCatalogue">{{ t.close_catalogue }}</RpButton>
        </div>
      </RpPanel>
    </div>

    <section v-if="removing" class="architect__confirm architect__sheet" role="alertdialog" :aria-labelledby="removeId" data-confirm>
      <p :id="removeId" class="architect__question">{{ fill(t.remove_confirm, { id: removing.id, pieces: removing.pieces }) }}</p>
      <div class="architect__confirm-acts">
        <RpButton data-action="keep-plot" @click="removing = null">{{ t.remove_no }}</RpButton>
        <RpButton variant="primary" data-action="confirm-remove" @click="removePlot">{{ t.remove_yes }}</RpButton>
      </div>
    </section>

    <RpPanel v-if="marking && hasMark" class="architect__form" :title="t.form" data-form>
      <p class="architect__size" data-size>{{ size }}</p>
      <div class="architect__front">
        <RpButton data-action="turn-front" @click="turnFront">{{ t.turn_front }}</RpButton>
      </div>
      <form novalidate @submit.prevent="savePlot">
        <fieldset class="architect__kinds">
          <legend class="architect__label">{{ t.kind }}</legend>
          <RpChip
            v-for="kind in ['Residential', 'Industrial']"
            :key="kind"
            :pressed="form.kind === kind"
            :data-kind="kind"
            @click="form.kind = kind"
          >
            {{ t[`kind.${kind}`] }}
          </RpChip>
        </fieldset>
        <RpField v-model="form.price" :label="t.price" inputmode="numeric" data-field="price" :invalid="problem?.field === 'price'" />
        <RpField v-model="form.weeklyTax" :label="t.weekly_tax" inputmode="numeric" data-field="weekly-tax" :invalid="problem?.field === 'weeklyTax'" />
        <RpField v-model="form.height" :label="t.height" inputmode="numeric" data-field="height" :invalid="problem?.field === 'height'" />
        <p v-if="problem" class="architect__problem" role="alert">{{ problem.text }}</p>
        <div class="architect__form-acts">
          <RpButton data-action="clear" @click="clearPlot">{{ t.clear }}</RpButton>
          <RpButton variant="primary" type="submit" :disabled="saving" :aria-busy="saving" data-action="save">
            {{ saving ? t.saving : t.save }}
          </RpButton>
        </div>
      </form>
    </RpPanel>
    </template>
  </div>
</template>
