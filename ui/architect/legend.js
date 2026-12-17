// The keys the bar shows for what the architect is doing: each a row of keys and the text that names what they do
// (ui.architect.legend.*). Keys in one string are alternatives side by side ("Q E"), joined with + when held together
// ("Ctrl+Z"); the mouse's are named as RpKey draws them.
const VIEW = [
  { keys: "W A S D", text: "move_view" },
  { keys: "mouse-right", text: "turn_view" },
  { keys: "mouse-middle", text: "zoom" },
  { keys: "L", text: "hide" },
];
const LOOK = [
  { keys: "mouse-right", text: "look" },
  { keys: "W A S D", text: "fly" },
  { keys: "mouse-middle", text: "forward" },
  { keys: "V", text: "orbit" },
];
const OWN_VIEW = [
  { keys: "mouse-middle", text: "pick_crosshair" },
  { keys: "C", text: "pieces" },
  { keys: "L", text: "hide" },
  { keys: "B", text: "plot_view" },
];
const EDIT = [
  { keys: "W A S D", text: "move_piece" },
  { keys: "Z+W Z+S", text: "raise" },
  { keys: "Q E", text: "turn_piece" },
  { keys: "Shift", text: "fine" },
  { keys: "F", text: "drop" },
  { keys: "Ctrl+C", text: "copy" },
  { keys: "Ctrl+mouse-left", text: "drag_copy" },
  { keys: "Shift+mouse-left", text: "drag_view" },
  { keys: "T", text: "rings" },
  { keys: "Ctrl+D", text: "duplicate" },
  { keys: "Delete", text: "remove" },
  { keys: "X", text: "let_go" },
];
const FRONT = { keys: "R", text: "front" };

function buildKeys(canTurnFront) {
  return [
    { keys: "C", text: "pieces" },
    { keys: "mouse-left", text: "pick" },
    { keys: "Ctrl+mouse-left", text: "pick_more" },
    { keys: "P", text: "on_plot" },
    { keys: "Ctrl+V", text: "paste" },
    { keys: "Ctrl+Z", text: "undo" },
    ...(canTurnFront ? [FRONT] : []),
    { keys: "G", text: "grid" },
    { keys: "B", text: "own_view" },
    { keys: "Esc", text: "leave" },
  ];
}

export function legendOf({ building, editing, playerView, lookingAround, canTurnFront }) {
  if (editing) return EDIT;
  const view = playerView ? OWN_VIEW : lookingAround ? LOOK : VIEW;
  return building && !playerView ? [...view, ...buildKeys(canTurnFront)] : view;
}

// "Z+W Z+S" as [["Z", "W"], ["Z", "S"]].
export function keyGroups(keys) {
  return keys.split(" ").map((group) => group.split("+"));
}
