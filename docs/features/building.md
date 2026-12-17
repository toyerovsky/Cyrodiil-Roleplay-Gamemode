# Building

## 1. What it is

Plots of land the staff mark out on a grid, and pieces of the game's own buildings, fences and furniture placed on them
from architect mode: a page over the game with a catalogue of pieces, each drawn by the game, dragged into the world
under the mouse, seen from a camera of the mode's own over the plot. The staff on duty build on every plot and mark
them. A player buys a plot for sale at its sign and builds on it, with the characters they let build there and, when
they share it, their faction's ranks that hold Build, and may put it up for sale again. Everything placed stands
finished at once, paid for in building materials (planks, stone bricks, iron ore) from the builder's pack.

## 2. Rules (as the staff see them)

- **The grid**: a tile is one square of the game's terrain, 128 of its units, 1.83 m. An exterior cell is 32 by 32
  tiles, so plots line up with the cells. A plot is a rectangle of whole tiles along the world's axes.
- **Marking a plot**: `/aplot new` opens architect mode. A drag on the ground from one corner to the other marks it,
  then a form asks its kind (Residential or Industrial), price and tax a week in gold, and its height in metres. Mark the
  plot saves it, stands its sign, and opens the plot to build on.
- **How a plot shows**: a green outline and its sides shaded green at 40% (`ILocalProps.PlaceFill`, a box filled in a
  translucent colour), the same on the plot built on and every plot while choosing, and at 80% on the plot being marked,
  so it shows well while it is made. Only the
  sides across the plot from the view are shaded, as if each showed only its inner face, so the near ones never hide
  what is built behind them; from over the plot all four are. They follow the view as it moves.
- **Looking after the plots**: the admin panel's Plots tab (`/admin`, for a role with `aplot`) lists every plot with its
  owner, size and pieces, found by its number, owner or builder. A plot picked shows its place, owner, terms and
  builders, and buttons that run `/aplot`: Go there (to its sign), Give to a character (by full name or `#id`, offline
  too) or Take from the owner, Put up for sale or Keep off sale (for a plot nobody owns), Price and tax, Height, the
  kind, Let a character build or Stop one, Share with the owner's faction or stop, and Remove the plot (the admin types
  its number first). A change of owner ends the sharing, which was the old owner's.
- **An event plot**: nobody owns it, kept off sale, and only the characters the staff let build there build on it. Its
  sign says it is not for sale and offers no Buy.
- **Removing a plot**: Remove the plot in the panel while building on it, or Remove beside it in the list while
  choosing, asks first (Esc or Keep it leaves it). Removed, it goes with every piece on it as `/aplot remove` takes it,
  and whoever built on it goes back to the list.
- **The ground**: the land is seldom level, so a plot's ground is halfway between the heights where the drag began and
  ended. Its height counts from there. A plot reaches down without end: a piece may sink as deep as it likes, and the
  outline is drawn 50 m under the ground so it shows below a dip.
- **The front and the sign**: a plot's sign stands at the middle of its front, 60 cm outside it, its face turned away from
  the plot (the for-sale mesh reads along its own -X, so it stands turned back from the side's outward yaw), on the land
  there (`ILocalProps.TryFindGround`: a line down that goes on beneath trees, rocks and pieces to the
  landscape). While marking, the front is the side facing the camera, and the sign shows where it will stand. R or
  Turn the front moves the front to the next side, while marking or later on the plot built on (with nothing picked).
- A side is at most 64 tiles (`building.mostTiles`), gold from 0 to 1,000,000, a height from 1 to 100 m. A plot may not
  cover another plot of the area.
- **Choosing a plot**: `/abuild` off a plot opens architect mode on a list of the plots within 100 m, the nearest
  first, and their outlines in the world. A click on a plot's ground or its Build opens it to build on, New plot marks a
  new one (as `/aplot new`), and Plots in the bar goes back to the list from building or marking.
- **Building**: `/abuild` on a plot opens architect mode there, over the plot with its tools, so a piece standing there
  can be picked and moved at once. C or Pieces opens the catalogue over the whole screen: the categories as the game's
  tabs, each piece with its picture. A piece dragged out of it closes it and stands where the mouse lets go, on the
  ground or on the highest thing under its whole footprint, and is picked once it stands. The catalogue opens again
  where it was left: the same tab, words, chips and kit, and each tab's list (each kit's in Kits) scrolled as far as it
  was, also after architect mode is opened again; a new search starts at the top. Its box shows green where it fits and
  red where not. A piece fits when every corner
  of its box stays on the plot's tiles and its top stays under the plot's height. It may sink into the ground. Pieces
  may overlap.
- A click on a piece picks it and leaves it where it stands: the game outlines it and a green box marks it. It moves only
  once the mouse goes more than 6 px with the button down. The mouse wheel turns the piece the mouse carries, otherwise
  it brings the view nearer.
- **The gizmo**: from the middle of a picked piece's box stand three arrows along the world's axes, red for X, green for
  Y, blue for up, sized to the view. The page draws them over everything, at the points `ICamera.TryProject` gives each
  frame (`ArchitectOverlay` sends them when they move), so nothing in the world hides them; the arrow a press would grab
  lights up under the mouse. A drag on one carries the piece along that axis only, shown as a carried piece is (green where it
  fits): along X and Y it snaps to the grid, up and down to the panel's height step from the plot's ground.
- **A picked piece** takes the keys: WASD or the arrows (keys or the buttons in its panel) move it along the ground, up
  being the axis of the grid nearest to where the camera looks, so it moves as the keys read on screen (10 cm steps with
  the grid off). Z held with W and S (or Shift+Up and Shift+Down) raises and lowers it 10 cm, Q and E turn it 15
  degrees (Shift: 1 cm, 1 degree). F (To the floor) lets it fall onto what is under it, or onto the plot's ground, as a
  carried piece settles; the game's own furniture cannot fall, it stands in its own way. Ctrl+C copies it, Ctrl+V puts
  the copy down under the mouse, with its turn, Ctrl+D (Duplicate) puts a copy where it stands, which fits wherever
  it does, to be moved off it with the keys. A copy is picked once it stands. Delete removes it, X lets go of it. With nothing picked, WASD
  move the view again.
- Every step goes to the next whole step in its direction, not by the step: at 34 cm, up by 25 is 50 then 75, down by
  25 is 25 then 0. Heights count from the plot's ground, turns from 0 degrees, the arrows from the grid's lines, so a
  piece off the grid comes back onto it with one press (`BuildingGrid.StepToward`). G changes the grid the mouse snaps to: whole,
  half or quarter tiles, or none.
- **Undo**: Ctrl+Z, or Undo in the panel, takes back the architect's newest change on the plot: a piece placed goes, a
  piece moved goes back (moves of one piece, or of the same pieces together, in a row go back to where the first began),
  a piece removed stands again, a house taken apart is whole again, pieces moved or removed together go back together.
  The server keeps the last 20 changes of each architect (`ArchitectChangeRegistry`, a step of one or more pieces each),
  through a relog but not a restart, and a piece placed again stands as it stood, its fit not judged again. A removed
  plot leaves nothing to undo, and removing a plot cannot be undone.
- **Lights**: the Lights tab holds 16 of the game's lights (candles, candlesticks, a candelabra, floor candlesticks,
  chandeliers, wall sconces, hanging lamps, a lamp post). A light piece is the light form's mesh (a light form's blueprint is the game's candle or lamp prefab, whose construction
  script gives its mesh component the mesh the blueprint names in its StaticMesh default, which the SDK's props read), and every player's game
  draws its blueprint's own lights and flames with it: the SDK's prop adds a copy of each `PointLightComponent` (and any
  other light) and `NiagaraComponent` the blueprint has, its colour, brightness and reach the template's, placed where the
  blueprint places it. A campfire or a forge burns and lights alike. The remaster colours a light form's light at run
  time from the form's TES record (`UTESObjectLIGH.Data`), so the SDK reads it and gives the copied light that colour and
  reach (the record's radius in the game's units, 1/70 m each). A light form whose blueprint has no light of its own
  gets a point light from its record, as bright as an eighth of a candela a unit of its reach. Oblivion's fire forms
  (`FireOpenSmall`, `FireTorchLarge`) are left out of the catalog: their only effect is a 2006 one, which draws plain
  squares however it is played, and the remaster shows its fires with prefabs of its own instead. The Lights tab has the
  remaster's own fires as pieces: a brazier fire, campfire flames, a bonfire, a fireplace fire, a fire on the ground, a
  torch flame and a candle flame, each a Niagara system the SDK's prop plays (a prop's asset may be one), walked
  through, with a light of the piece's own (`light` in `building.pieces`: red, green, blue and its reach in
  centimetres, sent with the pieces in `PiecesStood` and stood by every player's game with `ILocalProps.PlaceLight`). A
  fire has nothing to click: it is picked from the list of the plot's pieces.
  The game's braziers are bowls only: a fire of the Lights tab burns in one.
  The catalog names some light forms only by their bare mesh (the cathedral crypt lights): `import_catalog.py` places
  every light by its form, `/Game/Forms/worldobjects/light/<editor id>`. A light casts shadows as the game's does. A chandelier is let fall like any piece: raise it to the ceiling (Z+W, or the plot's ground under
  Stand on).
- **Furniture markers**: furniture carried or picked in architect mode shows the game's own markers where it docks a
  character, as the Construction Set shows them: the game's marker mesh of each kind (lying down, sitting), in green
  wireframe so its capsule hides nothing (the engine's `WireframeMaterial`), standing
  where the character is put and facing as they will, which is also where they stand again as they get up. Only the
  markers the furniture uses are shown. `tools/building/make_furniture_markers.py` reads them out of the furniture's
  meshes in the shipped archives (`Oblivion - Meshes.bsa` and the Shivering Isles' and Knights' ones, their FRN extra
  data) into `Building/furniture-markers.json` (186 forms), turned into the mode's frame as the house shells are; the
  server sends them with the pieces and the catalog's search results (`ArchitectFurnitureMarkers`), the client draws
  them (`FurnitureMarkerShapes`).
- **Doors**: the Doors tab holds doors and gates the game animates where they stand (17: coastal, Chorrol, Imperial,
  Bruma, Skingrad and Leyawiin doors, a tower, cellar and ship's door, farm, stick, wooden and iron gates). Placed, each
  is the game's own door, made by the server as an SDK `Door` (its open or shut state is every player's), and it swings
  open when used. A door that leads elsewhere does not animate, so none such is offered: each one listed is one the
  game only ever places without a teleport (`tools/building/door_uses.py` counts both uses of every door in
  `Oblivion.esm`), and the TesterPlayground plugin's animated doors near Aleswell are among them.
- **Tabs that search the catalog**: every tab but Kits lists its own pieces first, then, under From the catalog, the
  catalog's props its preset finds (`building.presetSearches` in `server/config.json`: a tab, the record types such as
  `DOOR` or `FURN`, the catalog's categories such as `clutter`, each with everything under it, and words, a prop having
  one of them; a tab listed more than once lists what any of its searches finds): Houses the architecture with "house",
  Floors "floor", Farm "farm", Fences "fence", Doors every `DOOR`, Lights every light form and whatever is named as a
  brazier, torch, fireplace, forge, campfire, fire pit, chandelier, candelabra, candle, sconce, lantern or lamp (whether
  one glows is its blueprint's to say, which only the game reads), Furniture `furniture`, Decoration `clutter`. The words typed narrow both, the tab's own pieces by their
  name, and the size chips the props. Another tab starts without the words typed for the last one.
- **The catalog**: the last tab, Catalog, searches every prop the game draws (8,727, from the team's OB:MP asset catalog,
  https://catalog.obmp.readym.io): words match the start of a prop's words in its name, editor id, keywords and
  description, and chips keep to what it is (furniture, containers, doors, lights, plants, other) and how big (under
  50 cm, up to 2 m, 2 to 5 m, over 5 m). It lists the props the game places most first, 48 at a time, Show more adds
  the next. Each shows the catalog's own picture, its editor id and size, and is dragged onto the plot as any piece.
  The base game's furniture becomes the game's own to sit on or sleep in, an empty container one to open, a door whose
  name says it is animated (`Anim`) one that swings. A container with something in it, any other door, a form with a
  script of its own (the platform opens and shuts a door by activating it, which runs the script: the doors that moved
  the architect to them in a test were most likely scripted ones, unconfirmed) and anything of a DLC plugin (its form id needs a load order) stands as a mesh, so no prop gives
  away the game's loot.
- **The pieces on the plot**: On the plot (P) lists every piece of the plot by name, lights, pieces under water and the
  game's own furniture too, and a few words narrow it. A click picks a piece, Ctrl+click adds it or takes it away,
  Shift+click picks every row from the one clicked before, Pick all picks every row shown, a double click turns the
  view to look at it.
- **Collision**: Collision in the picked piece's panel (pressed while every picked piece collides) lets the picked
  meshes be walked through, or block the way again. A placed piece starts as its piece says (`collides` in
  `building.pieces`, true unless set), the catalog's plants (`FLOR`) walked through, a field of potatoes is no wall.
  The game's own furniture, containers and doors collide in their own way and stay so. Kept on the piece
  (`plot_objects.collides`), sent with the pieces to the players' games near (`PiecesStood`). Not undone by Ctrl+Z.
- **Picking many**: a drag over the ground (not on a piece) draws a box, and the plot's pieces whose middle it holds on
  the screen are picked; with Ctrl or Shift held it adds them, and a click with Ctrl or Shift adds a piece or takes it
  away. A click on the ground lets go of them. Pieces picked together show their boxes, and the gizmo stands at the
  middle of them all: WASD and the arrows, the gizmo's arrows, Z+W and Z+S, Q and E move and turn them together, by the
  selected piece's step (the one picked last), turned round their middle, so they keep how they stand to each other.
  Delete removes them all. Every one must fit, and none may go past the 3x3 cells around where it stands (the SDK
  writes an object's position only there, `MoveRules`: a far one is moved there in steps), or the change is refused whole, and the server writes them in one go
  (`PlotBook.MoveObjectsAsync`, `RemoveObjectsAsync`). Copying, duplicating, letting fall and taking apart are for one
  piece. Dragged on the gizmo, a group of up to 50 shows its own meshes moving (and a refused drop puts them back), a
  larger one its outlines, as each mesh moved costs a call into the engine a frame. The game's objects (furniture, a
  container, a door) show their outlines either way.
- **Kit parts stand upright**: some kits are made lying down (Anvil's coastal cottages), and their houses stand each
  part up with a pitch or a roll. The client learns the turn each mesh has most often in the catalogue's houses
  (`ILocalProps.TryListParts`) and stands the part so when it is placed on its own, measured as it then stands.
- **Kits**: the Kits tab holds the parts of the game's own houses (walls, roofs, floors, beams, the insides), a kit
  each: Bruma's lower and middle houses and the middle one's inside, the town house and its insides, Anvil's three
  coastal cottages and their inside, Anvil's coastal town house and its inside. A chip over the parts picks the kit.
  The parts are made for one house each, not as blocks that fit any other: a kit's parts fit its own houses.
- **Break apart**: a picked house (or any piece of many meshes) is taken apart into the kit's parts it is built of,
  each where it stood, in one change: a wall can then be taken away, moved or duplicated, and the rest still fits. It
  is refused for the game's own furniture, a piece of one mesh, more than 200 parts (a farmhouse is hundreds of roof
  tiles), a part stretched or mirrored, and a part no kit lists (the client logs its mesh, for a kit to add).
- **The view**: architect mode looks down at the plot from a camera of its own, the plot whole at first, turned the way
  the player looked. WASD moves it over the ground, the right mouse button held turns it round and tilts it, the mouse
  wheel brings it nearer or further. It stays over the plot and up to 10 m past its edges (marking: within 120 m of
  where the player looked when it began). The character stands where it was.
- **Looking around**: V or Look around in the bar turns the view in place where it stands, as a first person's eyes
  do, up and down as far as straight, for building inside a house: the right mouse button turns it, WASD flies where it
  looks (9 m a second), the wheel moves it forward and back. V again turns round the point ahead of it, the view where it
  was. It stays over the plot and its margin, and opening another plot starts round it again.
- **Turning on any axis**: T, or Gizmo: Turn in the panel, swaps the arrows for three rings round the gizmo's middle, red
  round X, green round Y, blue round Z. Dragging a ring turns the picked piece, or the pieces picked together, round
  that axis through their middle, in steps of 15 degrees, or by single degrees with the grid off: a wall leaned, a
  beam laid on its side, a roof piece tipped. The ring under the mouse shows white. Axes: World rings round the world's
  axes, Along the piece and By its length round the piece's own, as it is turned. Ctrl+drag leaves the piece and places
  a turned copy. A piece of furniture, a container or a door is the game's own object and stands upright: with one
  picked only the ring round Z shows, and the server refuses a pitch or a roll for one (`ArchitectRules.IsTiltAllowed`).
  A move sends all three turns (x, y, z, yaw, pitch, roll), so a tipped piece keeps its tip when it is moved or turned
  with Q and E. The box a tipped piece is judged by still turns by its yaw alone.
- **The gizmo's way**: Axes in the panel. World: the arrows and WASD go along the world's axes, snapped to the grid's
  lines. Along the piece: they go along the picked piece's own turn, by the grid's step (or the height step up) from
  where it stands, so a floor turned 30 degrees goes a tile along its own edge. By its length: along its own turn by its
  own length on that axis, so a copy lands edge to edge with it at any angle. Pieces picked together go by the selected
  one's turn.
- **Ctrl and Shift on an arrow**: Ctrl+drag leaves the piece where it is and places a copy where the drag ends (picked
  once it stands, to drag the next one; pieces picked together are copied together and stay picked). Shift+drag takes
  the view along by as much as the piece moves.
- **The player's own view**: B gives the game its camera back. With nothing picked or carried, the pieces shut and no
  question asked, the game has the mouse and keys: the player walks and looks as ever, into a house, with a crosshair in
  the middle of the screen and only the bar on the page. Middle mouse picks the piece at the crosshair and C opens the
  pieces: the page then takes the mouse and keys to drag, turn and move it as over the plot, from where the player
  stands, and gives them back once the piece is let go (X, Done or Esc). B goes back to the view over the plot.
- **Hiding the interface**: L hides every panel, the gizmo and the catalogue, in either view: only the world is left on
  the page, so a click still picks and places, and nothing hidden takes one. L or C brings it back.
- **The panel** at the left: the grid (whole, half or quarter tiles, or none), how far Q and E turn (90, 45, 15 or 5
  degrees, Shift 1), how far a piece goes up and down (1, 5, 10, 25, 50 or 100 cm, Shift 1), and what a piece stands on
  (what is under it, or the plot's ground).
- Esc lets go of what the mouse carries, then the catalogue, then the piece picked, then the plot marked, then leaves.
- Architect mode closes off duty, out of the world, more than 100 m from the plot, or when the plot is taken away.
- `/aplot remove` takes away the plot the staff member stands on with every piece on it. `/aplot list` lists them.
- The drawer's catalogue is `building.pieces` in `server/config.json`: a key (kept with every piece placed, so never
  renamed), a name, a category, the game's form, a scale and the plots it may stand on. A server that lists its own
  replaces the shipped one whole.

## 2a. Buying a plot (as a player sees it)

- **At the sign**: H before a plot's sign, within 3 m in front, opens the plot's page as it opens a notice board: its kind, size, how high it may be built, its price, its tax a week and the gold the player
  carries.
- **Buying**: Buy for the price takes the gold from the purse and makes the plot the character's. Shut, with the reason
  on the button, when the character carries too little, owns as many plots as a character may (`plotsPerCharacter` in
  `building` in `server/config.json`, 1 by default), or the plot is another's or theirs already.
- **The page closes** when the player walks more than 5 m off, the plot goes, or the player leaves the world. It follows
  the purse and the plot while open: a plot bought by someone else meanwhile shows as taken.
- **The sign stands** while nobody owns the plot (for sale or kept off it by the staff), and on an owned plot only while
  its owner offers it. An owned plot not offered has no sign, and H finds nothing there. In architect mode on the plot
  its sign always stands, and anyone who builds there picks it and moves or turns it as a piece, within 5 m of the
  plot's edge (inside it or out). It is one a plot: it is never removed, copied, taken apart or moved with other pieces
  ("The plot's sign stays"). The client carries it as the piece of the plot's id negated (`BuildingProps.SignIdOf`),
  under the catalogue key `plot.sign`; the server's `Architects.MoveSign` moves it.
- **Selling one's plot**: Owner in architect mode, Sale: a price in gold (1 to 10,000,000) and Put up for sale, or Take
  off sale. The sign comes back at the plot at once for everyone near. A buyer pays at the sign as for any plot; the
  gold goes into the seller's bank account, online or not, with a line in their chat if they are on. The buyer takes the
  plot with all that stands on it; the seller's builders and the faction share end, and the plot is off sale again.

## 2a2. Building materials (as a player sees it)

- **Every piece costs materials** from the builder's pack and the chests on the plot (outside and in its home),
  taken as it is placed, the pack first: a bed 2 Plank, a chest 2 Plank and 1
  Iron Ore, a fireplace 5 Stone Brick, a house frame 12 Plank, a whole house 30 Plank, 10 Stone Brick and 2 Iron Ore, a
  fence 1 Plank, a catalog prop by its size. A placing they cannot pay for is refused with what is missing. A chest
  counts while the server has its cell loaded: always on the plot one stands on, in the home while it is live.
- **Where they come from**: Plank is the Jobs mod's plank from felling trees (the custom item `jobs.firewood`), Stone
  Brick any of the game's five from the quarry, Iron Ore from ore nodes. A trader set up as `/anpc here trader builder`
  (the builder's supplies) sells all three with a torch and a repair hammer.
- **Taking a piece away gives back half** of what was paid for it, rounded down. Ctrl+Z of a placing gives everything
  back; Ctrl+Z of a removal takes back what the removal gave, and is refused while the builder lacks it. A piece taken
  apart keeps what was paid with its first part.
- **The page shows** the materials in the pack and the plot's chests in the bar, and each piece's cost on its tile,
  the materials short in red. It follows them once a second.
- **The staff on duty** build for nothing and are given nothing back. Pieces placed before costs came in were paid
  nothing and give nothing back. A home's own starting pieces cost nothing.
- **Server owners** set the materials (`materials`: a key, a name, the items that count as it, `0x...` or
  `custom:<key>`) and the prices (`costRules`, the first rule a piece matches: by key or key start with `*`, a word of
  its name, its category, its kind of object or a prop's size) in `building` in `server/config.json`. A wrong rule
  stops the mod at start.

## 2b. Building on a plot (as a player sees it)

- **Who builds**: the owner of the plot; the characters the owner lets build there; and, when the owner shares it with
  their faction, the members whose rank holds Build (the owner's faction as it is now: leaving it takes the plot from
  it). The staff on duty build everywhere. Everyone who may build on a plot moves and removes every piece on it.
- **Building**: `/build` on such a plot opens architect mode there, as the staff's `/abuild`, with every piece of the
  drawer and the catalog, the gizmo, groups, undo and collision. Off one, it lists the plots within 100 m the player may
  build on. Marking plots, turning a plot's front and removing a plot stay the staff's: a player's page offers none of
  them, and the server refuses them.
- **How much**: a player's plot holds at most 100 pieces (`mostPiecesOnPlayerPlot`), shown beside the plot's facts as
  "4 of 100". The server holds at most 5,000 pieces on all its plots together (`mostPiecesOnServer`), the staff's too.
  A house of the catalog is one piece, however many meshes it stands as. Both in `building` in `server/config.json`.
- **Who builds with the owner**: Builders in the bar, the owner's alone, lists the characters let build there (Stop
  lets one go), takes a player's number to let them build (Let build, 20 at most, `mostBuildersOnPlot`), and Share with
  my faction. `/plot invite <number>`, `/plot remove <name or #id>`, `/plot builders` and `/plot share on|off` do the
  same from the chat, on the plot of the owner's own stood on, or their only one. A player let build is told so.
- **Losing it**: a builder let go, a faction left, a rank without Build or a plot no longer shared closes architect mode
  for them within a second, and every change they send after is refused.

- **Locking**: Lock and Unlock on the G wheel lock the nearest container or door within 2.5 m on a plot one builds on,
  or inside its home. A lock is the game's own at level 100, "needs a key", so no lockpick or spell opens it. A door
  locked while it stands open is shut for everyone (`Doorway.IsOpen`), as the game leaves an open door open, lock or
  not, until it loads again. A home's doors lock as one: locking the door into it on the plot, or a door out of it
  inside, locks them all, and a home that is not live gets its doors locked when it goes live (`Homes`). Anyone inside a
  home passes its doors out: a lock keeps others out, never in. A player's game is told a pass once the door's ref
  reaches it (`LockPassRegistry`, `LockPassSyncSystem` in the SDK's client), as the server sends the passes on joining
  an area, before the refs. Whoever
  may build on the plot gets a pass to it (the SDK's `ILockPasses`): their game shows it open and the server lets them
  through. The passes are given when a thing is locked and again each time a player enters an area, since home copies
  of one interior share reference ids. The server still refuses anyone else as a backstop: "It's locked." for a
  chest's menu (`ContainerOpenEvent`), its things (`ItemTransferEvent`), a door (`DoorTransitionEvent`) and a load
  door, a home's among them (`LoadDoorRequestedEvent`). A home leaves a locked door shut when it unlocks the doors of
  a house for sale. Locks are kept in `plot_locks` by the plot and the reference's id there, and go with the plot. Not
  checked in the game yet.

## 2c. A home inside a plot (as a player sees it)

- **What it is**: a plot's home is an interior of the game's, a world of its own for that plot: every home of the same
  interior is a copy nobody else's reaches. It goes with the plot: whoever may build on the plot builds inside, and
  selling or removing the plot takes the home along.
- **Choosing it**: Home in architect mode's bar, the owner's and the staff's on a plot outside, lists the interiors with a
  picture each: six houses for sale the remaster ships (Waterfront shack, the Bravil, Leyawiin, Cheydinhal and Bruma
  houses, Arborwatch), bare, and a farmhouse of Aleswell. A click makes the home that interior, or changes it while
  nothing stands in it (`building.homeInteriors` in `server/config.json`). Rosethorn Hall is left out: its copy keeps the
  house's NPC and a quest item. An empty room was tried in Aleswell's dummy cell: with no floor the game held the
  character falling and shaking.
- **The shell of the house beside it**: a home door on a plot makes the home the shell of the game's building placed on
  the plot nearest the door: the house's own interior meshes, walls and floors with no furniture, as the game's own
  interior behind such a house is built (FarmHouse01 gives `FarmHouseInterior01`, HouseLower01 `HouseLowerinterior01`;
  `building.houseShells`, 171 buildings). The shell stands in the Aleswell farmhouse's copy (`shellInterior`), 30,000
  game units off its rooms (`shellAwayX`), with a copy of the plot's door into the home in each doorway of the shell (any
  interior of the game built with that shell has a door in), to leave by, and a door marker where one arrives by each.
  One comes in by the doorway on the side of the house the plot's door stands (a town house wide has one on its short
  side and one on its long side). They are placed the first time someone comes in, who is held
  still until their first move key (at most `shellHoldSeconds`, 30 s), as a game stands a solid mesh a moment after a
  load. The game freezes the character where it has them when the hold comes, which may be after a short fall through
  the shell not standing yet, so the client (`HomeHold`) puts the frozen character back on the arrival spot the hold
  names (`HomeHeld`) and logs each time it does. The position reads a move a few frames late, so after a correction it
  waits for the reading to change (at most a second) before judging again, and makes at most five. The spot is 30 cm
  over the marker (`HomeRules.ArrivalLift`). On the way in or out, while held, and 5 s after coming in or after the
  hold lets go, the character takes no harm (`Homes.CheckHarm`), so a drop before the shell stands cannot kill. One
  found 10 m or more under the arrival spot (and within 50 m of it across, so a reading from before the load does not
  count) after the hold let go is put back on it, spared again (`Homes.CatchFall`, logged as a warning). Coming out
  where they stood going in, a character is put 50 cm further from the door and 30 cm up, so the game does not push
  them off the door. A building no door of the game stands on gets the shell named after it (AnvilLCHouse01: AnvilLCHouse01Interior);
  a plot whose houses have no shell gets HouseLower01's (`shellFallback`). While the home holds its own pieces alone and
  nobody is inside, it follows the houses and doors placed, moved or removed on the plot: its pieces go and the new
  shell's come on the next visit. A home chosen with Home, or one with anything else in it, stays.
- **The walls while building**: architect mode never picks the shell, it picks what stands inside through it, and Walls
  in the side panel sees through it (60% by default, 100% as it is): the shell is drawn in a translucent plaster colour.
- **Going in**: a door into the home, from Doors (the doors named "into the home"), stands on the plot as any door. E on
  it goes through: as a load door, as through the town's own door into that house, load screen and all, or, where the
  game takes it as a plain door (a shell's, or before its teleport is given), the door stays shut and the character is
  taken in. They arrive on the home's door marker nearest the doorway on the side of the house they came in by, else
  where the game's own door puts the player, a metre over it so that they drop onto the floor.
- **Door markers**: the construction set's teleport marker, in Doors, shown in architect mode alone and moved as any
  piece. In a home it is where one arrives (a shell's home starts with one); on a plot, where one comes out by the door
  nearest it. Without one, a character comes out where they stood going in, turned round, else by the plot's sign.
- **Locks**: a house for sale is locked until bought, its doors too, and a load door without a lock of its own takes the
  lock of the door it leads to. A home door gets an open lock of its own, the house's door it leads to is opened on every
  game that sees the home door, and inside a home every door the server holds is opened.
- **Inside**: `/build` (or the staff's `/abuild`) opens architect mode on the home, its view starting over the character,
  titled with its interior: no tiles,
  no sign, built on anywhere inside, at most 300 pieces (`mostPiecesInHome`) beside the server's 5,000. Chests and
  furniture placed inside keep what they hold in the home's own save.
- **Going out**: the interior's own front door, or a door into the home placed inside, takes the character back out. A door
  between the interior's own rooms (Arborwatch's floors) stays inside.
- **Leaving the game inside**: the character comes back in the town's own copy of that house and is let out at once to
  the plot.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| `/aplot new`, `remove`, `list` | Staff on duty: mark a plot, take the one stood on away, list them | `Building/BuildingCommands.cs` |
| `/aplot sweep` | Staff on duty: takes away the building's furniture, containers and doors within 50 m that no plot holds | `BuildingReferences.SweepNear` |
| `/aplot go`, `owner`, `sale`, `terms`, `height`, `kind`, `builder`, `share`, `remove` `#plot` | Staff on duty: a plot by its number, as the admin panel's Plots tab runs them | `Building/PlotAdministration.cs` |
| `/admin`, tab Plots | Every plot and the buttons above | `ui/admin/PlotsTab.vue`, `AdminPanel.SendPlotsAsync` |
| `/abuild` | Staff on duty: architect mode on the plot stood on, or the plots near to choose from | `Building/BuildingCommands.cs` |
| `/build` | A player: architect mode on a plot they may build on, or such plots near to choose from | `BuildingCommands.RunPlayerBuild` |
| `/plot invite`, `remove`, `builders`, `share` | The owner: who builds on their plot with them | `BuildingCommands.RunPlayerPlot`, `PlotSharing` |
| Builders (architect mode) | The owner's panel of the same | `ui/architect/App.vue`, `Architects.OnInviteAsked` |
| The architect page | Catalogue (C), picking, the plot's form, Leave | `ui/architect`, `Building/ArchitectOverlay.cs` (client) |
| B, middle mouse, C | The player's own view and back; in it, pick the piece at the crosshair or open the pieces | `Building/ArchitectOverlay.cs` (client) |
| H before a sign | Any player: the plot page, Buy | `Building/PlotSales.cs`, `ui/plot`, `Building/PlotSaleOverlay.cs` (client) |
| Home (architect mode) | The owner or staff: the plot's home, its interior | `ui/architect/App.vue`, `Architects.OnHomeChosen` |
| A door into the home, E | Into the plot's home; the interior's own door, or a home door inside, out | `Building/Homes.cs` |
| WASD, right mouse button, wheel | Move, turn and bring the view nearer, in architect mode | `Building/ArchitectCamera.cs` (client) |

Both commands are an administrator's. Reading a sign is everyone's.

## 4. How it works

- **Database**: `plots` (area, first tile, width and depth in tiles, ground height, height, kind, price, weekly tax,
  owner, the sign's spot) and `plot_objects` (plot, the piece's key, position, rotation, state). A plot taken away takes
  its pieces with it. A character deleted from the database leaves its plot with no owner and off sale (a bought plot
  is off sale), as an event plot, until the staff put it up for sale.
- **In memory**: `Plots` keeps the plots (`PlotRegistry`), the pieces on them (`PlotObjectRegistry`) and the catalogue
  (`PieceRegistry`). Every change is written first and kept after.
- **The pieces in the world**: each player's game stands the signs and pieces of the plots near its character as meshes
  of its own, with collision (`Building/BuildingProps.cs`, server and client), as the notice boards do. Near is within
  `showPiecesWithinMetres` (600 m) of a plot's edge (`PlotReach`), and a plot told stays a tenth farther. The server
  sends the plots near (`PlotsHere`) as the character comes into an area or walks near one or away, a plot's pieces once
  (`PiecesStood`, 250 a message), then only what a change did (`Plots.PiecesChanged`: the pieces it stood or moved, and
  `PiecesGone`), to the players told that plot alone. A plot no longer listed takes its pieces down. The client moves a
  piece only moved instead of standing it again, and architect mode redraws what is picked only when a picked piece
  changed. So a change costs the players near that plot, by the size of the change, never every player of the area. A solid mesh
  stood within moments of a load showed but blocked nothing (a player who joined walked through a house until a door
  beside it opened), so the SDK stands one only once the character has been in the world 5 s after a load, and one
  kept from before the load is stood again then.
- **The view**: `Building/ArchitectCamera.cs` puts the SDK's `ICamera` at a distance from a point on the ground, looking
  down at it (`ICamera.Set`, a glide in and out, then set again each frame it moves), and gives the game's camera back
  on leaving (`ICamera.Reset`). The page sends WASD as held, the right button's pixels and the wheel's notches, and
  holds the input meanwhile, so the game's keys do nothing. In the player's own view the page says when it needs the
  mouse and keys (`ArchitectWantsInput`), and the client holds or releases the input by it; the game's camera stays
  where the player left it while they edit. A load takes the camera away: it is set again.
- **The mouse in the world**: the page sends where the mouse is as a fraction of the screen. The client asks the SDK's
  `ILocalProps.TryTraceScreen` for the line the camera casts through that point and what it hits first: the ground, or a
  piece (`Building/ArchitectWorld.cs`). The piece carried is a mesh without collision, which the line passes through, and
  a piece picked to move is taken down while it is carried. The piece's box is let fall from a little above that point
  (`ILocalProps.FindRest`) at the snapped spot, so it rests on what is under its whole footprint.
- **The game's own objects**: a catalogue piece can be `Furniture` or a `Container` with its form (`object` and `form`
  in `building.pieces`): beds, chairs, stools and benches to sit on or sleep in, and empty chests, cupboards and drawers
  to open. The server makes it in the cell it stands in under a ref id of its own (`Building/BuildingReferences.cs`),
  `plot_objects.ref_id` keeps it, and the cell's save keeps the object. The players' games show it as the game's own,
  and architect mode picks it by its ref id (`ILocalProps.TryTraceScreen` reports `ScreenHit.Reference`). Its yaw is
  given less 90 degrees: an object's actor faces its heading itself, unlike a character's pawn
  (`BuildingReferences.ObjectYawOffset`). Pieces placed
  before a piece became furniture stay meshes.
- **Whole pieces**: a form the Remaster builds of a kit (a house, a stable, a well) is a blueprint of many meshes. The
  SDK's props stand every mesh of the blueprint's construction script, each where the blueprint places it. An instanced
  mesh (a roof of tiles) stands once for each of its instances, a mirrored one (the other half of a roof) mirrored too.
- **The outline**: `ILocalProps.Highlight` gives the prop's meshes the custom depth stencil the player's character
  outlines what it looks at with (`HighlightCustomStencil`), so the game's own outline draws it. The game's furniture
  is not a prop: only the green box marks it.
- **The asset catalog**: `tools/building/import_catalog.py` reads the catalog's download of every prop
  (`catalog.json.gz`) and writes `src/CyrodiilRP.Server/Building/props.json`, built into the server: the props the game
  draws, one a line, with the game build they come from. The server never asks the site, so it changes only when the
  file is imported again for a newer build. The server reads it on a thread of its own as the mod starts
  (`PropCatalog.ReadShipped`) and the plots are shown only after, so a placed prop's key is always found. Each prop is
  a piece keyed `prop.<its catalog key>` (`PropKeys`) in the Props category, beside the drawer's pieces in
  `PieceRegistry` but never sent with the drawer: the page asks `ArchitectSearch` and `PropSearches` answers
  `ArchitectFound` with a page for the page and each prop's key and asset for the game, which then carries, measures and
  places it as a drawer's piece. The props already standing on any plot are sent with the drawer when the mode opens,
  and a prop placed is sent to the other architects open, so they can pick it. The search (`PropIndex`) keeps every word
  of every prop in order, so a word of a search finds the words starting so by a binary search, off the update thread
  (the index is read only once built). The pictures are the
  catalog's thumbnails, loaded by the page from the site (`CatalogPropRegistry.Site`): one that does not load is drawn
  by the game as a drawer's piece is.
- **Kits in the catalogue**: `building.kits` in `server/config.json` (the shipped ones in `ShippedKits.cs`, written by
  `tools/building/make_kits.py` from the game's own list of assets, which `tools/building/list_game_assets.py` reads out
  of the game's `.utoc`). A kit names its meshes by their folder under the game's architecture, and each mesh is a piece
  keyed `kit.<its name>`, so a key never changes while the game keeps the mesh.
- **Taking apart**: the SDK's `ILocalProps.TryListParts` gives every mesh a form stands as, with its place, turn and
  scale from the form's origin (the same parts the props stand). The client turns each by the piece's yaw from its
  origin and sends them (`ArchitectBreakApart`), the server checks every part is a kit's mesh that fits the plot, and
  `PlotBook.ReplaceObjectAsync` takes the piece away and writes the parts in one transaction. A part keeps its pitch
  and roll.
- **Pictures**: the client draws each piece once a session, one at a time while architect mode is open
  (`ILocalProps.DrawPicture`: the piece stands in full detail, out of sight, for ten frames, then a scene capture
  draws its own colours, unlit, `Building/PiecePictures.cs`), the pieces the drawer shows first, and hands the page a
  PNG with a clear background. A piece not drawn yet shows an empty frame.
- **What a plot costs the game**: every piece is a prop of the SDK's, and the SDK keeps one unmoved for a second
  Static for the engine, so its shadow stays cached as players walk by and its collision is a static body, then
  Movable again for as long as architect mode moves it. It draws a prop out to 150 times its bounding sphere's radius
  (at least 40 m, a piece 4 m across or more at any distance), and a light out to 5 times its reach (at least 80 m).
- **Fit**: `PlotBox.Judge` (in `CyrodiilRP.Common`, so the client and the server judge alike) turns the piece's box by
  its yaw and holds every corner to the plot. The server cannot read a mesh: the first architect's game to carry a piece
  measures it (`ILocalProps.TryMeasure`) and sends the box, which the server keeps until a restart. A piece nobody
  measured yet is judged by its origin.
- **Checks**: the server checks every change again (`Architects`, `ArchitectRules`): the spot, the piece, the fit, the
  plot's form and that the sign stands at the plot's edge.
- **Who may build**: `PlotAccessRules.Decide` (owner, invited, faction or none, unit tested) and `PlotAccess`, which adds
  the staff on duty with `abuild` and looks up the owner's faction and the builder's rank (`FactionPermission.Build`,
  which leaders hold as every permission). `Architects.CheckSession` asks it before every change a game sends
  (`TryFindBuilding`), so losing the right stops the next change at once, and the watch closes the mode within a second.
- **Builders**: `plot_builders` (plot and character, both cascading) and `plots.shared_with_faction`, read at start with
  the plots (`PlotBook.LoadBuildersAsync`, the character's name joined in) and kept in `PlotBuilderRegistry`.
  `PlotSharing` is the one place that changes them, for `/plot` and the page alike, with the audit `plot.builder_add`,
  `plot.builder_remove` and `plot.share`.
- **The staff's changes**: `PlotAdministration` reads a character by name or id from the database
  (`CharacterBook.FindByNameAsync`, by the name key), writes the owner (`PlotBook.SetOwnerAsync`) or the terms
  (`PlotBook.SetTermsAsync`: kind, price, tax, height and `plots.for_sale`) and lets `PlotSharing` change the builders
  and sharing past the owner's limits, with the audit `plot.owner` and `plot.terms`. `PlotSaleRules` reads a plot nobody
  owns that is off sale as `NotForSale`, and `PlotAccessRules` lets the builders the staff let build on such a plot.
- **The limits**: `Architects.RefuseMore` before a piece is placed, a piece taken apart into more and a removal undone.
- **Buying**: `PlotSales` judges the buyer (`PlotSaleRules.Judge`), takes the gold, then writes the owner with
  `PlotBook.BuyAsync`, an update that holds only while the plot still has the seller it had (nobody, or its owner) and
  is still for sale, so of two buyers at once one gets it and the other has the gold back. A failed write gives the gold
  back too. In the same transaction the plot goes off sale and unshared, and its builders go. The seller is paid by
  `BankAccounts.DepositAsync`. Audit `economy.plot_buy`, with the seller.
- **Resale**: `plots.for_sale` on an owned plot means its owner offers it (`Architects.OnSaleAsked`,
  `PlotBook.SetSaleAsync`, audit `plot.offer_for_sale`); the migration `PlotResale` took every owned plot off sale.
  `PlotSaleRules.ShowsSign` decides the sign: `BuildingProps` sends each plot's role (0 home, 1 outside with its sign, 2
  outside without) and tells the plots again on a change, and the client's `BuildingProps` stands or takes down the sign.
- **Materials**: `BuildingMaterials` counts, takes and gives the materials in a pack (`Inventories`), all of a bill or
  none; `PieceCosts` prices a piece from `BuildingSettings.CostRules` (a catalog prop's size from `PropIndex.SizeOf`);
  `MaterialBill` is a bill, stored as `iron:1,plank:2` in `plot_objects.paid`. `Architects` takes the bill before a
  placing and gives it back if the placing fails, gives half back on a removal (`GiveBack`), and records what moved in
  `ArchitectChange.Moved` so an undo moves it the other way. The page gets the pack's materials and `pays` in its state,
  each piece's cost with the pieces and the catalog's search results, and a new state when the pack changes
  (`ArchitectSession.Held`, looked at every second).
- **Strays**: the server holds a cell's objects only while a player is near it, so a piece of furniture, a container or a
  door whose piece goes while its cell is not loaded (a plot removed from the admin panel far away) cannot be deleted
  then. `BuildingReferences.Delete` keeps its ref id in `stray_references` and tries again every second; it goes once
  its cell loads, and one waited for 30 days is dropped. A ref id a piece holds again is never taken. Objects left before
  this (no row names them) go with `/aplot sweep` near them: server-made, of a form a piece stands as, held by no piece.
- **Doors taken away**: removing a door piece deletes the server's `Door` with it. A door made before deletion knew doors
  stayed in its cell's save: at load, every door the server made of a catalogue door that no piece holds is deleted
  (`BuildingReferences.SweepDoors`, by the SDK's `ServerRefIds.IsServerMade`).
- **The plot's pieces on the page**: with every state of a plot built on, the server sends its pieces' ids and keys
  (`ArchitectPlotPieces`), again when anyone changes that plot, and the page names them from the drawer and the catalog.
  The box picks from that list: the client projects each piece's middle (`ICamera.TryProject`).
- **Audit**: `plot.mark`, `plot.sign`, `plot.remove`, `building.place`, `building.move`, `building.move_group`,
  `building.break_apart`, `building.remove` and `building.remove_group`.

### Homes

- **A home is a plot row** (`plots.home_of` the plot outside, `plots.interior` its interior's key, no tiles and no sign,
  one a plot), so its pieces, undo, the piece list and who builds there are a plot's. `PlotRegistry` keeps homes out of
  every area's list of plots; `Plots.FindOutside` gives the plot whose owner and builders a home's are.
- **Its dimension**: `Homes.Ensure` makes a persistent dimension named `cyrodiilrp-home-<home id>-<interior>` covering the
  interior's cells, seeded, the first time a character goes in after a start, so its chests and furniture are saved
  with it. A home whose interior changed gets a dimension of its new name.
- **The load door**: `Homes.LinkDoors` sets each home door's `DoorwaySeedOrigin.LinkedRefId` to its interior's own door
  (`HomeInteriorSettings.Door`), and the SDK's client gives a server-made door so linked the game's teleport of the
  town's door into that interior (`DoorControl::TesLink`, log `[Door] door ... leads to ...`). The load door hook asks
  the server, `Homes.OnLoadDoorPassed` sets the home's dimension for the area behind it.
- **E on a plain door**: `Homes.OnDoorOpened` refuses a home door's `DoorTransitionEvent` and takes the character in or
  out. The client tells its own door ref from the server's (`RefIdComponent`) to link a door the server made.
- **Locks**: `Homes.UnlockDoors` opens every locked `Door` of a live home's dimension. The client's
  `DoorControl::TesOpenLock` gives a linked home door an open lock of its own and opens the door it leads to (log `[Door]
  door ... are open, whatever key their pair takes`), as the engine keeps a load door pair's lock on one of the two.
- **Shells**: `tools/building/make_house_shells.py` writes `ShippedHouseShells` from Oblivion.esm and the asset catalog:
  the static nearest each interior's first town door (12 m at most, not clutter by its name) is its building; in the
  first room of the interior, the statics named as interior meshes the catalog has are its shell, each where it stands
  from the spot the town's door puts the player. Its doorways are the doors of every interior with the same main shell
  mesh, carried over by that mesh's place (closer than 1.2 m is one doorway), each with where the town's door into it
  stands on the building along the building's own axes (`HouseShellDoorSettings`), which `HomeInteriorRules.WayFor`
  matches to the plot's door. `ShellInteriors` makes a shell a home's interior (`shell-<building>`), `HomeStarts`
  places its pieces on the first arrival once the server knows the cell (tried every 0.5 s for 30 s), and on a later arrival makes again any of the home's game objects (doors, containers, furniture) whose ref is gone, as after a lost save, 3 s after the player comes in (`HomeStarts.TryRemake`, the new ref id kept with `Plots.SetObjectRefAsync`, the old one taken away as a stray if it ever shows), `Homes.OnArrived`
  holds (`Player.IsFrozen`, a staff freeze outlasting it; the client's `HomeHold` asks to be let go at the first move
  key),
  and `HomeInteriorPicker` keeps an untouched shell home (its pieces all `HomeStartRefs`) on the house nearest the door
  (`HomeInteriorRules`), and places a shell's pieces again when they no longer match it (a shell gained a doorway). The client marks a shell piece (role 2 in PiecesStood) not pickable (SDK
  `ILocalProps.SetPickable`, the screen trace passes through it) and draws it in `M_SimpleUnlitTranslucent` below 100%
  (`BuildingProps.SeeShellsThrough`).
- **Out**: `Homes.OnLoadDoor` refuses the interior's own doors to anywhere else and teleports the character out.
  Their dimension goes back to the main one only once they stand outside, where it reloads nothing.
- **Trips and visits**: `HomeTripRegistry` follows each character in and out (Entering, Inside, Leaving, given up after
  60 s); `home_visits` keeps who is inside across a restart.
- **The game's objects inside** are looked for in the live homes' dimensions too (`BuildingReferences.TryFindEntity`).

## 5. Not built yet

- Players: a plot owned by a faction itself rather than shared by its owner.
- The plot's storage in a window, blueprints built when the storage holds the materials.
- The weekly tax and what happens when it is not paid.
- Removing the flora on a plot (trees, bushes and rocks are the SDK's `IFoliage`, plants are `Flora` entities).
- Snapping to the piece next to the one carried.
- The view ignores what stands in its way: tilted low behind a hill or a house it looks through them.
- The pictures in the interior chooser are the interior's first letter until pictures are taken in the game.
- Trespassing inside a home: the house's cell and its things belong to their seller, so every move inside is
  trespassing and every item is red. Ownership is not synced yet.
- A home's save stays on the server after its plot is removed.
- A carried piece of furniture leaves the object where it stood until the server moves it.
- The pictures still show the far detail of some meshes.
- Snapping a kit's part to the next one: a part from the drawer snaps to the grid, not to the parts beside it.
- The page gets the whole catalogue (about 560 pieces) with every change, about 70 KB.
- A door placed once stood at another angle than the one shown while carried. It did not show again after architect
  mode was opened anew, and its cause is not known.
- Not checked in the game yet: homes (the dimension, going in through the load door and by a plain door, door markers, the arrival
  spot and turn, going out by the interior's door, a door placed inside, building inside and chests keeping their
  things, a restart and leaving the game inside), the list of the plot's pieces and looking at one, the box and pieces moved, turned and
  removed together and their undo, the catalog (that the page loads the site's pictures in the game's browser, carrying,
  measuring and placing its props, its furniture, containers and doors, a prop placed by another architect), the lights (their brightness, colour and where each sits on its mesh; the game's own flames are not drawn, and the log names what a light's blueprint has besides meshes as `Not drawn`), the plot page at a sign and buying, removing a door and the sweep of doors left behind,
  the doors (that they swing for every player, and their turn), the gizmo as the page draws it over the game, the shaded sides (the fill's colour and opacity are set under the names
  the engine's own coloured materials use, `Color` and `GizmoColor` with its alpha, and `Opacity`, unchecked on the
  game's translucent debug material), the kits' parts and their pictures, breaking a house apart, the view (`ICamera.Set` has not run in the game anywhere yet), that the mouse finds the
  world through it, the glide back on leaving, the pieces as other players see them, the game's own furniture and
  containers (sitting, sleeping, opening, moving, removing, after a restart), the unlit pictures.
