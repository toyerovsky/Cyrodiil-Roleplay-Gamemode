# Design

Pictures for the pages and models that the game does not have. The pages use the pictures from `ui/rp/art` as webp.

## Recraft

The Recraft MCP server (`mcp__recraft__*` in Claude Code) pays with the credits of the Recraft account. Each picture
keeps its original and its cut-out in `recraft/<group>/`, and `recraft/to_ui.py` makes the page's copy (quality 88
unless given, for the colour and the edges both). A picture shown in a circle that fades out keeps no cut-out, and
`recraft/to_round.py` makes its copy instead:

```powershell
python -I design/recraft/to_ui.py design/recraft/<group>/<name>_cut.webp ui/rp/art/<name>.webp <size> [quality]
python -I design/recraft/to_round.py design/recraft/<group>/<name>.webp ui/rp/art/<group>/<name>.webp <size> [quality]
```

| Picture | Page copy | How |
|---|---|---|
| `recraft/seal/imperial_seal.webp`, `imperial_seal_cut.webp` | `ui/rp/art/seal.webp`, 200 px, shown at 104 | `recraftv4_1_raster`, 1:1, one image, then `remove_background` (3 credits). The prompt: "A single round red sealing wax seal seen straight from above, deep crimson wax with irregular poured and squashed edges, glossy highlights, the centre stamped with an embossed coiled dragon emblem inside a ring of small laurel leaves, in the style of the Septim Empire of Cyrodiil from The Elder Scrolls, medieval, realistic material, soft studio light, centred, isolated on a plain flat light grey background, no text, no letters, no ribbon, no paper" |
| `recraft/specializations/<name>.webp`, `<name>_cut.webp`, one per specialization | `ui/rp/art/specializations/<name>.webp`, 128 px (83 KB for the nine), shown at 64 | The private style "Cyrodiil RP parchment ink" (`f5451ab9-ab6b-4f33-a85f-b5e138cf2084`), made from `lore-book.webp`, `d20.webp` and `gambling.webp` so the pictures match them; 1:1, two images each, the better one, then `remove_background` (about 60 credits for the nine and the retries). Each prompt is "A <name>'s emblem standing free with no frame: <subject>, hand-drawn medieval ink illustration, bold dark brown outline, engraving hatching, muted sepia and parchment colours with <accent>, centred, isolated on a plain flat white background, no plaque, no badge, no backing shape, no border, no text". Subjects: knight, a heater shield with a rearing dragon in faded red, a longsword and a flanged mace crossed behind it; barbarian, a battle axe with a fur pelt and a bone fang charm; ranger, a longbow and a quiver of fletched arrows with oak leaves; wizard, a long gnarled staff held diagonally, a claw gripping an orb in flame and blue sparks; alchemist, a mortar and pestle, a round flask of bubbling potion and herbs; illusionist, an ornate half mask under curling smoke; healer, a rolled linen bandage with a red ribbon, a vial of red draught and white flowers; smith, an anvil with a hammer and tongs crossed above it and sparks; thief, an iron ring of lockpicks and a skeleton key, a dagger and a coin pouch. Asking for "no cross" keeps a Christian cross off the shields and pouches |
| `recraft/guides/<topic>.webp`, one per guide | `ui/rp/art/guides/<topic>.webp`, 512 px (about 430 KB for the eleven), shown at 520 in a circle fading out | `recraftv4_1_raster`, 1:1, two images each, the better one, no cut-out (about 46 credits for the eleven), then `recraft/to_round.py` makes the page's copy: the corners the circle hides one flat colour. Each prompt is "Sepia ink and graphite sketch on aged parchment, in the manner of a Renaissance artist's notebook study, fine cross-hatching, warm umber and brown ink with soft graphite shading, high fantasy medieval empire. Subject: <subject>. Centered composition, the drawing fades softly into bare parchment toward the edges. No text, no letters, no words, no frame, no border." Subjects: welcome, a hooded traveller seen from behind on a stone road, looking at a walled city on a lake island with one tall slender white tower; trader, a shopkeeper weighing goods on brass scales before shelves of bottles, bread and cheese; bank, a banker behind a carved counter with stacks of coins, a ledger and a strongbox; stable, a stablemaster in a leather apron holding a saddled horse by a timber stable; mentor, a grey-bearded master at a lectern with a sword and shield, a staff and flasks, and a hammer on an anvil; foreman, a foreman with a pickaxe at a quarry, a cart of cut stone, firewood and a dock crane; notice board, a roofed board on a post in a cobbled square, notices pinned with nails; gambling, two players' hands at a tavern table with dice, a dice cup, a pot of coins and tankards; dice, polyhedral dice tumbling across a tray by a dice bag; lore, an open journal with a sketched portrait and handwriting, a quill and a seal; exchange, two travellers striking a deal, a coin purse for a wrapped sword |

The seal closes the name letter (`ui/creator`): faded while the name is not whole, pressed once it is. The
specializations' pictures stand beside each specialization in the mentor's window (`ui/mentor/pictures.js`). The
guides' pictures stand on the right of each guide's card (`ui/guides/pictures.js`) and, small, in the menu's Help tab.

## Models

The mode's own meshes. `models/fishing-rods/make_rods.py` builds the three fishing rods in Blender 4.2 from code
(`fishing_rods.blend`, with previews unless given `--no-render`), `export_rods.py` bakes each on a UV map of its own
into the two textures the game's base material takes (colour with the occlusion in it, and NNRM: the normal's X and Y
as DirectX has them, roughness, metallic) and exports it as FBX, with five bent meshes of it for a fish's pull,
`check_export.py` reads the export back, measures it and renders previews, and `unreal/build_pak.ps1` imports the
meshes into an Unreal Engine 5.3.2 project named as the game (the remaster's engine) and cooks them into
`CyrodiilRP_P.pak`, `.utoc` and `.ucas`. They are kept in `mod/paks` (Git LFS, as the server cannot run Unreal),
`pack.ps1` puts them into the mod's client half, and the launcher copies every `.pak`, `.utoc` and `.ucas` of a
server's mods into the game's `Content\Paks\~OblivionMp` as a player joins, before the game starts and mounts them:

```powershell
$blender = "C:\Program Files\Blender Foundation\Blender 4.2\blender.exe"
& $blender -b --factory-startup -P design/models/fishing-rods/make_rods.py -- <dir> --no-render
& $blender -b --factory-startup -P design/models/fishing-rods/export_rods.py -- <dir>/fishing_rods.blend <export dir>
& $blender -b --factory-startup -P design/models/fishing-rods/check_export.py -- <export dir> <preview dir>
design/models/fishing-rods/unreal/build_pak.ps1 -Source <export dir> -Work <unreal dir> -Out <pak dir> -Engine "C:\Program Files\Epic Games\UE_5.3"
```

The container is built outside the repo and copied into `mod/paks` only once the offline check of the game-assets
skill ("Checking a container without the game") has passed for every asset in it: from `mod/paks` it reaches every
player who joins.

A rod lies along +Y in Blender, the hand at the origin, the tip where a staff's head is, so it hangs on the hand as the
game's staves do. The reel is under it, its handle on the -X face: the angler's left, where the left hand turns it
(`A_Fishing_Reel`). Its bent meshes, `SM_FishingRod_<Grade>_Bend1` to `_Bend5` (`BENDS` in `export_rods.py`:
10, 22, 36, 52 and 70 degrees at the tip), are the baked rod with its blank turned into an arc of the same length toward the
guides from the top of the grip on, so they keep its UVs, textures and material instance, and the grip, the butt and
the reel stay where the hand holds them. `rods.json` in the export lists every mesh with its box and the centre of its
tip ring, where the line leaves the rod, in Unreal's centimetres: `check_export.py` and the import both hold the
meshes to it, and the client's constants come from it.

The container holds no material: the game's engine is Unreal 5.3.2 changed by its makers, and a
material the stock engine cooks crashes it on load ("Bad export index"). The rods' material instances take the game's
own `MI_T_BaseMaterial_FPSClippingFix`, which the project stands in for at its path and never ships. The cook saves
each property with its name (`-VersionCookedContent`): the game's classes carry fields stock 5.3.2 lacks (three more
in `FBodyInstance`, from 5.4), so properties saved by their place in the class, as a cook does by default, land on
the wrong fields and crash it. The game's own mappings (`Mappings.usmap` of the research) show its classes' fields. The client holds `/Game/CyrodiilRP/Fishing/SM_FishingRod_<Grade>` when the game has it, and the
grade's staff when not.

## Animations

The mode's own animations. **The route is proven in the game** (seen 2026-11-28): the first one, the angler's reeling
on the game's staff pose, cooked as below and put by hand into the game's `Content\Paks\~mods`, loads without a crash
and plays in the `UpperBody` slot, the left hand turning the reel on the rod. **The set made for fishing that this
folder builds now has not been in the game yet:** it passes the offline check and was judged on its preview sheets,
nothing more. A new container goes into `~mods` by hand first and into `mod/paks` only after that.

`models/fishing-anim/make_fishing.py` makes the set from code in Blender 4.2, under `/Game/CyrodiilRP/Fishing`:

| Sequence | Length | | Starts on, ends on | What the client hangs on it |
|---|---|---|---|---|
| `A_Fishing_Hold` | 4 s | loop | itself | waiting for the bite |
| `A_Fishing_Fight` | 2 s | loop | itself | the fish is on |
| `A_Fishing_Reel` | 3 s | loop | the fight's first key in all but the left arm | the handle turns 6 times, once every 0.5 s |
| `A_Fishing_Fight_Left`, `A_Fishing_Fight_Right` | 2 s | loop | itself | the rod leant to that side |
| `A_Fishing_Cast` | 1.4 s | one-shot | Hold, Hold | the rod is back at 0.45 s, its tip is fastest at 0.65 s |
| `A_Fishing_Windup` | 2 s | loop | itself | held while the cast is charged |
| `A_Fishing_Windup_Cast` | 0.9 s | one-shot | Windup, Hold | the cast from the wind-up: the tip is fastest at 0.18 s |
| `A_Fishing_Strike` | 0.5 s | one-shot | Hold, Fight | the hook is set |
| `A_Fishing_Twitch` | 0.5 s | one-shot | Hold, Hold | a flick of the tip |
| `A_Fishing_Show` | 6 s | loop | itself | the catch on the open right palm |

A pose is given as where the right fist is and where the rod points (the client hangs the rod on the right hand's
`Weapon_Socket`, so the right hand's pose is the rod's), the trunk's lean, turn and tilt, where the head looks and what
the left hand holds. From that the spine shares the turn out, both arms are solved by two-bone IK, the fists keep the
game's staff grip, and the arms' helper bones are keyed as the game's rig keys them: `fit_rig.py` learns that from the
game's own sequences (`rigmath.py` is what the two share). An animation is a few such poses with times and smooth
curves through them. The legs and the pelvis are the game's standing idle, held still. `make_fishing.py --sweep` and
`--comfort` list how far the wrists bend for other choices of a pose's numbers.

`unreal/build_pak.ps1` makes an Unreal Engine 5.3.2 project named as the game, imports the stand-in skeleton at the
game skeleton's path (`import_skeleton.py`), writes the keys into new sequences through the animation data controller
(`import_fishing.py`) and cooks them into `CyrodiilRPFishing_P.pak`, `.utoc` and `.ucas`, a container of its own beside
the rods'. It takes the place of the first container, `CyrodiilRPAnim_P`, which holds an `A_Fishing_Reel` too: the two
must not both be mounted. `check_fishing.py` holds each cooked sequence to a game sequence, to the keys written and to
the poses it must join, `preview_fishing.py` draws them on the game's figure with a rod (or the catch) in its hand
(`--views reel_front,reel_left --from 0 --to 0.5` for one turn of the handle, close on the reel):

```powershell
# In the research repo: the game's skeleton, the three sequences make_fishing.py names in SOURCES (sources.txt holds
# their object paths) and the game's fish. Its animation catalogue (out/catalog/animations/ue) holds every humanoid
# sequence decoded, which fit_rig.py learns from.
dotnet run -c Release --project tools/ue/UeExport -- json GAME_DIR <game json> --usmap tools/bin/usmap/Mappings.usmap OblivionRemastered/Content/Art/Character/Humanoid/SKEL_HumanoidSkeleton
dotnet run -c Release --project tools/ue/UeExport -- anims GAME_DIR <game keys> --usmap tools/bin/usmap/Mappings.usmap sources.txt

$skeleton = "<game json>/OblivionRemastered/Content/Art/Character/Humanoid/SKEL_HumanoidSkeleton.json"
$blender = "C:\Program Files\Blender Foundation\Blender 4.2\blender.exe"
python -I design/models/fishing-anim/fit_rig.py $skeleton <research repo>/out/catalog/animations/ue <dir>/rig.npz
& $blender -b --factory-startup -P design/models/fishing-anim/make_fishing.py -- $skeleton <game keys> <dir>/rig.npz <dir>
design/models/fishing-anim/unreal/build_pak.ps1 -Source <dir> -Work <unreal dir> -Out <pak dir> -Engine "C:\Program Files\Epic Games\UE_5.3"

# The offline check: <folder>/OblivionRemastered/Content/Paks holds hard links to the game's containers and the three
# files of <pak dir>. all.txt holds the object path of every sequence of the set and of the body's source sequence.
dotnet run -c Release --project tools/ue/UeExport -- json <folder> <json> --usmap tools/bin/usmap/Mappings.usmap OblivionRemastered/Content/CyrodiilRP/ Engine/Content/Animation/ OblivionRemastered/Content/Art/Character/Humanoid/SKEL_HumanoidSkeleton OblivionRemastered/Content/Art/Animation/Humanoid/ThirdPerson/Staff/Combat/Block/A_Humanoid_Staff_Block_Idle
dotnet run -c Release --project tools/ue/UeExport -- anims <folder> <decoded> --usmap tools/bin/usmap/Mappings.usmap all.txt
python -I design/models/fishing-anim/check_fishing.py <dir> <json> <decoded>
& $blender -b --factory-startup -P design/models/fishing-anim/preview_fishing.py -- <research repo>/tools/catalog <decoded> <rods export dir>/SM_FishingRod_Sturdy.fbx <SM_Fish.glb> <preview dir>
```

A cooked sequence is tied to its skeleton three ways, and the stand-in shares all three with the game's: the bones'
order (a track names its bone by index: the five FBX files give Unreal the game's order, and the import refuses any
other), the guid (written into the stand-in's file between the two runs of the editor) and the virtual bones (the
cook bakes a track for each). The sequences name the engine's own compression settings assets, as the game's
sequences do, not the ACL plugin's, which a new sequence of a stock project takes. The game-assets skill has the
rules and what taught them.

What the client must know of the set:

- A loop is made to be played again before it ends: its slow motion is at rest for the last 0.3 s and more (the reel's
  for 0.6 s), and the fight's shiver repeats every 0.2 s, so the 0.2 s the client cuts off (0.5 s for the reel, a whole
  turn of the handle) leaves no jump.
- A one-shot's last key is the first key of the pose that follows it, and its first key the first key of the pose it
  is played from, to a hundredth of a centimetre once cooked.
- The reel is turned on its left face, where the rods have the handle (`centrepin` in `make_rods.py`). The handle is
  part of the rod's mesh and stays still: the hand goes round the axle on the circle the knob lies on (`AXLE_Y`,
  `AXLE_Z`, `CRANK_RADIUS` and `KNUCKLE_X` in `make_fishing.py`, the mean of the three rods' reels, within a
  centimetre of each) and passes over the knob once a turn.
- The rod is turned 30 degrees about its length in the right fist from where the game's staff sits (`GRIP_ROLL`):
  `Weapon_Anchor` is keyed so in every sequence, and the reel hangs under the rod with the wrist straight. A pose of
  the game's own (the staff's idle) between two of these would turn the rod by that much.
- `A_Fishing_Show` keys `Weapon_Anchor` over the open palm, so the catch the client hangs on `Weapon_Socket` by its
  middle lies across the palm, back up, for a catch of about 45 cm (a shorter one floats a centimetre or two over the
  palm, a longer one sinks into it).
