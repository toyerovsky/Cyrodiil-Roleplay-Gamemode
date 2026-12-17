// Architect mode arrives as JSON: {tool (Choose, Mark or Build), plot: {id, kind, width, depth, heightMetres, price,
// weeklyTax, pieces} or null, plots: [{id, kind, width, depth, pieces, metres}] to choose from,
// kits: [{key, name}], categories, form: {kind, price, weeklyTax, heightMetres, mostTiles, mostGold,
// mostHeightMetres, tileCentimetres}}, again after each change the server took. The game says what the mouse carries
// fits (Fit), a turn it refused (Refused), the piece picked (Selected, its key or ""), the plot marked (Marked, width and
// depth in tiles, 0 for none), the grid (Step, steps a tile, 0 for none), when B gives the player their own view (PlayerView) and
// each piece's picture as the game drew it (Picture, its key and a PNG data URL), and the picked piece's gizmo where the
// screen shows it (Gizmo, {origin, x, y, z} with each [x, y] and a tip behind the view null, or "" for none).
// Points are fractions of the screen, from its top left. A search of the asset catalog's props goes as {ask, tab (Props,
// or a tab of view.presets), text, kind, size, first} and comes back as Found: {ask, ready, total, first, props: [{key, name, editorId, kind, size, placements,
// picture, description}]}. The plot's pieces come as PlotPieces, [{id, key, collides}], every piece picked as Picked (their ids, the
// selected one first), and the box a drag over the plot draws as Box ([x, y, x, y], or null once let go).
// The keys of the pieces shown go as one text, as ArchitectOverlay.KeySeparator splits it, and ids and the box's numbers
// as ArchitectOverlay.IdSeparator joins them.
const KEY_SEPARATOR = ",";
const ID_SEPARATOR = ",";
const readNumbers = (text) => (text ? text.split(ID_SEPARATOR).map(Number) : []);

export function createBridge(readym) {
  return {
    onLocale: (handler) => readym.on("Locale", handler),
    onState: (handler) => readym.on("State", (json) => handler(JSON.parse(json))),
    // The drawer's pieces in parts: the first starts the list again.
    onPieces: (handler) => readym.on("Pieces", (json, first) => handler(JSON.parse(json), first)),
    onFound: (handler) => readym.on("Found", (json) => handler(JSON.parse(json))),
    search: (query) => readym.sendArchitectSearch(JSON.stringify(query)),
    onPlotPieces: (handler) => readym.on("PlotPieces", (json) => handler(JSON.parse(json))),
    onPicked: (handler) => readym.on("Picked", (ids) => handler(readNumbers(ids))),
    onBox: (handler) => readym.on("Box", (box) => handler(box ? readNumbers(box) : null)),
    pickPieces: (ids) => readym.sendArchitectPickPieces(ids.join(ID_SEPARATOR)),
    showPiece: (id) => readym.sendArchitectShowPiece(id),
    // The picked pieces block whoever walks into them, or not.
    setCollision: (collides) => readym.sendArchitectSetCollision(collides),
    onAnswer: (handler) => readym.on("Answer", handler),
    onClosed: (handler) => readym.on("Closed", handler),
    onPlayerView: (handler) => readym.on("PlayerView", handler),
    // The player's own view, while the game has the input: C opens the pieces, L hides the interface.
    onOpenCatalogue: (handler) => readym.on("OpenCatalogue", handler),
    onToggleHidden: (handler) => readym.on("ToggleHidden", handler),
    // The page needs the mouse and keys (a piece picked or carried, the pieces open, a dialog), or the game may have them.
    wantInput: (wants) => readym.sendArchitectWantsInput(wants),
    onFit: (handler) => readym.on("Fit", handler),
    onRefused: (handler) => readym.on("Refused", handler),
    onSelected: (handler) => readym.on("Selected", handler),
    onMarked: (handler) => readym.on("Marked", handler),
    onStep: (handler) => readym.on("Step", handler),
    onPicture: (handler) => readym.on("Picture", handler),
    onBreakRefused: (handler) => readym.on("BreakRefused", handler),
    onGizmo: (handler) => readym.on("Gizmo", (json) => handler(json ? JSON.parse(json) : null)),
    signalReady: () => readym.sendArchitectReady(),
    // The keys held over the world: either adds to what is picked (a click, a box); on the gizmo Ctrl leaves a copy and
    // Shift takes the view along.
    grab: (x, y, piece, control, shift) => readym.sendArchitectGrab(x, y, piece, control, shift),
    // V: the view turns in place where it stands, or round the plot again. The game says which it does (LooksAround).
    lookAround: (looking) => readym.sendArchitectLookAround(looking),
    onLooksAround: (handler) => readym.on("LooksAround", handler),
    // The gizmo and the move keys: World, Piece (along its turn, by the grid's step) or PieceSize (by its own length).
    setGizmoSpace: (space) => readym.sendArchitectSetGizmoSpace(space),
    // The gizmo's arrows move the picked pieces, its rings (Turn) turn them round an axis.
    setGizmoTool: (tool) => readym.sendArchitectSetGizmoTool(tool),
    // The owner of the plot: who builds on it with them, by a player's number, a builder's character id, and their faction.
    inviteBuilder: (number) => readym.sendArchitectInviteBuilder(number),
    removeBuilder: (character) => readym.sendArchitectRemoveBuilder(character),
    shareWithFaction: (shared) => readym.sendArchitectShareWithFaction(shared),
    // The owner offers the plot for sale at a price in gold, or takes it off (false, 0).
    offerForSale: (forSale, price) => readym.sendArchitectOfferForSale(forSale, price),
    // The owner chooses the interior of the plot's home, by its key.
    chooseHome: (interior) => readym.sendArchitectChooseHome(interior),
    // How much of a home's walls show in architect mode, in percent.
    setShellOpacity: (percent) => readym.sendArchitectShellOpacity(percent),
    point: (x, y) => readym.sendArchitectPoint(x, y),
    drop: (x, y) => readym.sendArchitectDrop(x, y),
    cancel: () => readym.sendArchitectCancel(),
    turn: (degrees) => readym.sendArchitectTurn(degrees),
    raise: (centimetres) => readym.sendArchitectRaise(centimetres),
    step: () => readym.sendArchitectStep(),
    setStep: (steps) => readym.sendArchitectSetStep(steps),
    setSettle: (settle) => readym.sendArchitectSetSettle(settle),
    setHeight: (centimetres) => readym.sendArchitectSetHeight(centimetres),
    nudge: (forward, right) => readym.sendArchitectNudge(forward, right),
    remove: () => readym.sendArchitectDelete(),
    pan: (forward, right) => readym.sendArchitectPan(forward, right),
    orbit: (across, down) => readym.sendArchitectOrbit(across, down),
    zoom: (notches) => readym.sendArchitectZoom(notches),
    choose: (plot) => readym.sendArchitectChoose(plot),
    newPlot: () => readym.sendArchitectNewPlot(),
    undo: () => readym.sendArchitectUndo(),
    removePlot: (plot) => readym.sendArchitectRemovePlot(plot),
    copy: () => readym.sendArchitectCopy(),
    paste: (x, y) => readym.sendArchitectPaste(x, y),
    duplicate: () => readym.sendArchitectDuplicate(),
    snapToFloor: () => readym.sendArchitectSnapToFloor(),
    turnFront: () => readym.sendArchitectTurnFront(),
    breakApart: () => readym.sendArchitectBreakApart(),
    showing: (keys) => readym.sendArchitectShowing(keys.join(KEY_SEPARATOR)),
    deselect: () => readym.sendArchitectDeselect(),
    savePlot: (form) => readym.sendArchitectSavePlot(form),
    clearPlot: () => readym.sendArchitectClearPlot(),
    leave: () => readym.sendArchitectLeave(),
  };
}
