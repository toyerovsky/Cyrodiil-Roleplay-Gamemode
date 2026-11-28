---
name: game-assets
description: What the mode draws and plays from Oblivion Remastered (meshes, effects, sounds, materials) and how it makes assets the game lacks (Blender, Unreal 5.3.2, a container shipped with the mod), with the crashes that taught each rule and how to diagnose the next one. Use before picking a game mesh, effect or sound for the client, before making or changing a model, texture, material or animation of the mode's own, and when the game crashes on loading one.
---

# Game assets

The client draws and plays the game's assets by path: `ILocalProps.Place` a static mesh (`/Game/...SM_X.SM_X`),
`IVisualEffects.Play` a Niagara system, `ISounds.PlayAt` an `AkAudioEvent` asset (`/Game/WwiseAudio/<folder>/<event>.<event>`,
not a `.bnk`). What the game lacks, the mode makes itself. A sound is a file in `mod/sounds` (see below). A mesh or an
animation ships as a container (`mod/paks`, Git LFS) in the mod's client half: the launcher copies every `.pak`, `.utoc`
and `.ucas` of a server's mods into the game's `Content\Paks\~OblivionMp` as a player joins, before the game starts and
mounts them, and clears the folder at the next join.

## Picking the game's own

- **Judge by the asset, never by its name.** The first reel sound was `obj_trp_gears_slow`, picked by name: a looping,
  ringing trap mechanism that players heard as a bell. The first fish shoal was `NS_Static_SmallFishes_01`: hundreds of
  fish, a count no SDK call sets. Look at a render, listen to or measure a sound, before it goes in.
- **The research repo (oblivion-research) has the catalogues:** rendered props and items under
  `out/catalog/*/renders*`, exported meshes as `.glb` and materials as `.raw.json` under `out/catalog/*/ue`, Wwise
  events in `out/wwise/events/events.tsv` with their media in `media.tsv`, each event's `IsInfinite` (loops),
  `MinimumDuration` and `MaximumDuration` and `MaxAttenuationRadius` (0 is a 2D sound) in
  `out/ue/wwise-events/OblivionRemastered/Content/WwiseAudio/<folder>/<event>.json`, the folder giving the asset path.
- **Sounds:** `python -I tools/wwise/extract_wwise.py GAME_DIR OUT "pattern*"` in the research repo decodes the events'
  media to WAV. Without listening, measure them: length, how fast the envelope falls, onsets (clicks), how much of the
  energy sits in a few frequency bins (high means a ringing tone). A sound that does not loop is played again on a beat
  just under its `MinimumDuration`.
- **How loud a sound is in the game** is its WAV's level plus the Volume and MakeUpGain its event's bank sets on it and
  its parents (HIRC, version 150: property 0 Volume, 1 Pitch, 5 MakeUpGain), which shifts sounds by -17 to +20 dB: a
  raw WAV misleads. Media on bus 3570388967 are controller haptics, not audio: an interface event "0.11 to 0.24 s" long
  is haptics only.
- **Measure when a sound speaks, not only how loud it gets.** The fishing's first strain creak, `obj_trp_rope_stretch`,
  peaks 1.2 s in and was never heard as a warning on a 0.45 s beat. A warning must differ in kind from what it warns
  over (a tone over clicks, not more clicks): a squeak shows as harmonic partials, a bell as inharmonic ones.
- **The game has no fishing rod mesh,** and Nexus has none for the remaster (the original Oblivion's are in its old
  engine's format). Its staves (`SM_Staff01` and kin) hang on `Weapon_Socket` by the grip at the mesh's origin, the
  shaft along the mesh's Y, the head on Unreal's -Y.

## Making the mode's own

### Sounds

The fishing's own sounds are flac files in `mod/sounds/fishing`, which `pack.ps1` puts in the client half's `sounds/`;
the client plays them with `ISounds.PlayFile` by a full path from beside its DLL (`FishingSounds`). The platform mixes
them itself at 48 kHz, past the game's volume settings, reverb and pause, so they are exported at 48 kHz mono with
their peak at -3 dBFS and played at 0.35 to 0.6 of it. A loop at 44.1 kHz clicks at its seam. A file is at most 8 MiB
and 30 s, and 64 play at once.

`design/models/` holds each model's source as code, `design/README.md` the commands. The fishing rods are the worked
example: `make_rods.py` (Blender 4.2, from code), `export_rods.py` (bake and FBX), `unreal/build_pak.ps1` (Unreal Engine
5.3.2 at `C:\Program Files\Epic Games\UE_5.3`, from the Epic Games Launcher). The client holds the mode's mesh only
where `ILocalProps.TryMeasure` finds it and the game's stand-in elsewhere, since a player without the container must
still see something (`AnglerScenery.HeldRodOf`).

### Blender

- A model lies as the game asset it stands beside: a held thing along +Y, the hand at the origin. Blender's
  (x, y, z) in metres becomes Unreal's (x, -y, z) in centimetres.
- Bake on a UV map of its own. Long thin parts (a 2 m rod, a line) make long islands that the packer scales the whole
  sheet down for: cut them into pieces of about half a metre (`lathe_pieces`, `run_line`) and the sheet fills.
- Procedural patterns read their UVs through a named UV Map node, so the bake map can be made active without moving
  them.
- Cycles bakes no metallic pass, and its diffuse colour pass is black for a metal: route the Principled input into an
  emission and bake EMIT (`bake_input`).
- Hide every other object while baking ambient occlusion: objects at the origin shade each other.
- Preview lights: an area light's power over its distance, P / (pi d^2), is the irradiance in W/m2; keep it near
  daylight's 2 to 5. Ten times that bleaches every colour.
- Check the export by importing the FBX back into an empty Blender with only the baked textures and rendering it
  (`check_export.py`).
- A variant of a baked model (the bent rods) is the baked mesh with its vertices moved, not a model baked again: it
  keeps the UVs, so it wears the same textures and material instance and the container grows by mesh data only.

### Unreal, and the game's own engine

The remaster runs `5.3.2-237883`, Unreal 5.3.2 changed by its makers, partly with 5.4's code. Assets cooked by the
stock 5.3.2 must allow for that. With the rules below the rods load and show in the game (seen 2026-11-26):

- **Cook with each property saved by its name** (`BuildCookRun ... -VersionCookedContent`). The default cook saves
  properties by their place in the class, and the game's classes differ: its `FBodyInstance` holds
  `bOneWayInteraction`, `bOverrideSolverAsyncDeltaTime` and `SolverAsyncDeltaTime`, so a stock mesh's collision
  profile name landed on a bool and the game crashed (`ObjectSerializationError ... BodySetup ... Bad name index`).
- **Ship no material of the mode's own.** A stock-cooked `Material` crashes the game on load (`... Material ... Bad
  export index`). Make material instances of the game's materials instead: held things take
  `/Game/Materials/Template/MI_T_BaseMaterial_FPSClippingFix` with `BaseColor Map` (sRGB colour) and `NNRM Map`
  (non-sRGB: R and G the normal's X and Y as DirectX has them, green down, B roughness, A metallic), as the staves'
  `MIC_Staff01` does. It has no occlusion input, so the colour carries it. The project makes a stand-in at that path
  so the instance can name it, and the stand-in is never shipped (below).
- **The project is named as the game** (`OblivionRemastered`), so `/Game/` mounts where the game's does. The mode's
  assets live under `/Game/CyrodiilRP/`, a `PrimaryAssetLabel` there (chunk 1, `apply_recursively` off, so nothing it
  refers to follows it) puts them in `pakchunk1`, which ships as `CyrodiilRP_P.pak`, `.utoc` and `.ucas`; IoStore, shaders
  not shared. `build_pak.ps1` refuses a container holding anything outside `/Game/CyrodiilRP`: a copy of a game asset
  would replace the game's own.
- FBX from Blender needs `convert_scene_unit` on import, or a 2 m rod comes in 2 cm long. `import_rods.py` refuses
  a mesh of the wrong length.
- The PythonScript commandlet reads backslashes in `-script` as escapes: pass paths with forward slashes.
- A reimport over an existing asset keeps the import settings stored on it: import into an emptied folder.

### Checking a container without the game

Read it the way the game would, with the game's class layout:

1. A folder whose `OblivionRemastered/Content/Paks` holds hard links to the game's `.pak`, `.utoc` and `.ucas` (no copy,
   same drive) and the container.
2. `dotnet run -c Release --project tools/ue/UeExport -- json <folder> <out> --usmap tools/bin/usmap/Mappings.usmap
   OblivionRemastered/Content/CyrodiilRP/` in the research repo.
3. It reports no error even for a container that crashes the game. Read the JSON: a field where another belongs (the
   crashing rod showed `bOneWayInteraction` where `CollisionProfileName` is), a GUID of zeros, `CookedFormatData`
   null. A container the game will read has its properties, render data, mips and parents whole.

`python -I usmap_fields.py <Mappings.usmap> <oodle dll> <Class>...` (in this skill's folder) lists a class's fields in
the game, to compare with the stock headers in `UE_5.3\Engine\Source\Runtime`.

### Animations

`design/models/fishing-anim/` makes the mode's animation sequences under `/Game/CyrodiilRP/Fishing/` and cooks them
into a container of their own, `CyrodiilRPFishing_P`. **The route is proven in the game** (seen 2026-11-28): the first
sequence, `A_Fishing_Reel` on the game's staff pose, cooked by the rules below and put into `~mods` by hand, loads
without a crash and plays in the `UpperBody` slot, the left hand turning the reel on the rod. So the game reads a
sequence the stock engine cooked (its properties by name and its own data after them: the skeleton's guid, the
compressed bytes, the codec names), plays it through a dynamic montage, and finds it by path without an asset registry
entry. **The set made for fishing (eleven sequences) has passed the offline check and the preview sheets only:** it
goes into `~mods` by hand first, as any container.

Cooking a sequence the game will load:

- **A stand-in for the game's skeleton, at the game's path, never shipped** (chunk 0), as the rods' material parent.
  A cooked sequence is tied to its skeleton by three things, and the stand-in must share each:
  - the bones' order, since a track names its bone by index. Unreal's FBX import orders a mesh's bones by a
    depth-first walk and adds what a later mesh brings at the end. The game's skeleton (401 bones) is such a walk of
    371 bones and four additions, so five meshes imported in turn give its order. `import_fishing.py` refuses any other.
  - the guid, which the sequence saves and compares when it loads. Python cannot set it: `import_fishing.py` writes
    the game's into the stand-in's `.uasset` (16 bytes after the bones' name-to-index map) before the editor loads it.
    Any later change to the skeleton gives it a new one (adding a virtual bone did), so the skeleton is finished in
    a first run of the editor and only read in the second.
  - the virtual bones (the game has six, for the feet): the cook bakes a track for each, as the game's sequences have.
- **Keys go in through the animation data controller** (`sequence.controller`: `add_bone_curve`,
  `set_bone_track_keys`), not through an FBX, so no axes or units lie between the keys written and the keys cooked.
- **Bring every quaternion to unit length.** `UeExport` leaves the decoded ones up to 0.17% short at some keys.
  Unreal takes a key as given and made rotations 7 degrees off of them, on every bone at the same keys.
- **Name the engine's compression settings.** A new sequence in a stock 5.3 project takes
  `/ACLPlugin/ACLAnimBoneCompressionSettings`. The game's humanoid sequences name
  `/Engine/Animation/DefaultAnimBoneCompressionSettings` (and the curve and frame stripping defaults beside it), which
  holds the same eleven codecs in the game as in stock 5.3.2. The cook picks one and writes its name into the sequence
  (`AnimCompress_PerTrackCompression_0` so far, as the game's staff block idle has), and the game looks that name up in
  its own copy.
- **`TargetFrameRate`.** The game's sequences carry 30. Stock 5.3.2 leaves the class's 60000 and saves nothing, and
  Python holds the property read-only. The struct `get_editor_property` hands out is the object's own: setting its
  `numerator` sets the sequence's. For a read-only name on one object, the console's `set <object> <property> <value>`
  works (the stand-in's sockets).
- **What the stock cook does differently from the game's.** It orders the tracks by the skeleton, not as they were
  added (the map names the bones, so the order is free). It rounds to none a small constant rotation of a bone that
  moves no bone under it: three leg helpers (`calf_twist_02_l` and `_r`, `thigh_twist_01_l`) lose up to 6.2 degrees
  of twist in some sequences. The legs do not show a slot's pose (below).

Making a pose the game's character can take:

- **What the `UpperBody` slot covers.** The slot's pose goes into the game's own layer of lower and upper body
  (`TABP_HumanoidLowerAndUpperBody`, fed by `TABP_ReverseCharacter`), which lays it over the locomotion pose bone by
  bone, with rotations blended in the character's space: the settings (`LayerBlendSettings` of
  `ABP_Reverse_ThirdPerson_Humanoid`) take the upper body from `spine_05` on, the pelvis and the lower spine by a
  ramp, and take both thighs out again. So the arms, the head and the upper trunk are the sequence's, the legs are
  locomotion's, and the pelvis may be a mix: a sequence keeps its legs and pelvis as the standing idle
  (`A_Humanoid_Passive_Idle_01`) and does not count on them. With no sequence in the slot the body stands in the
  reference pose, arms spread: a one-shot ends on the first key of the pose that follows it.
- **A held thing's pose is the hand's.** The client hangs the rod on `Weapon_Socket`, the bone `Weapon_Anchor` under
  the right hand: a pose says where the fist is and where the rod points, and the hand, the arm (two-bone IK, the
  elbow a hinge about one axis) and the collar bone follow. `Weapon_Anchor` is a track like any other: turned about
  its Y it turns the rod in the fist (30 degrees here, so the reel hangs under the rod with the wrist straight: with
  the staff's own place the forearm must come at the rod from its right side), and moved off the hand it carries the
  catch over an open palm.
- **The fists are the game's.** A hand's 105 finger bones are copied from a game sequence as one piece (the staff
  idle's grip, the standing idle's open hand). The staff grip is a hammer grip: the forearm stands across what is
  held, so a rod along the forearm is a broken wrist. `make_fishing.py --sweep` prints how far a pose bends each wrist,
  and a key pose finds its own elbows (`settled`).
- **Helper bones are keyed as the game's rig keys them.** The game bakes about fifty helper bones of the arms and
  shoulders into every sequence (twist bones, corrective roots, bulge bones, the chest's and the back's muscles).
  `fit_rig.py` fits each as a polynomial of its driving bones' twist and swing from the reference pose, over 20 000
  poses of the game's sequences, and tests it on sequences it has not seen: the twist bones and the forearm's
  corrective root come out within a degree, the bulge bones about half way between right and left alone.
- **A loop is made for how the client plays it:** again 0.2 s before its end. Slow motion rests for the last 0.3 s,
  a shiver repeats every 0.2 s, and the reel's handle turns in whole turns of the 0.5 s the client cuts off there.
- **The reel's handle is on the angler's left.** With the reel under a rod that points ahead that is the mesh's -X
  face. On the +X face a left hand reaches the knob only with the wrist bent 66 degrees (`make_fishing.py --comfort`).
  The knob is part of the rod's mesh and does not turn: the hand goes round the axle on the knob's circle.

Checking and looking:

- `check_fishing.py` on what `UeExport json` and `anims` read from the container beside the game's (the commands are
  in `design/README.md`): every property and reference against a game sequence, the decoded keys against the keys
  written, the legs against the idle, every join of a one-shot and a loop, the fist's hold on the rod, the handle's
  turns, the time the rod's tip is fastest. `UeExport`'s JSON shows `CompressedDataStructure` only when the codec the
  sequence names is found in the game's settings asset.
- `preview_fishing.py` draws the decoded keys on the game's figure with a rod on `Weapon_Socket` (or the game's fish),
  through the research catalogue's own renderer, from behind the right shoulder, the front and the sides, or close on
  the reel. Look at the sheets before the game does: a stiff arm and a turned wrist show there.
- **If a sequence crashes the game,** `CrashContext.runtime-xml` names `AnimSequence` and the package. What the game
  has not shown yet: a sequence with curves or notifies (none is cooked so far), and a codec other than the per-track
  one the cook has picked for every sequence so far.

## When the game crashes on an asset

- The report: `%USERPROFILE%\Documents\My Games\Oblivion Remastered\Saved\Crashes\<newest>\CrashContext.runtime-xml`,
  its `ErrorMessage` names the package and the export. The client's log: the game's `Binaries\Win64\UE4SS.log`.
  `[ASSET] Asset not found in registry` there is harmless: the container brings no asset registry, the load goes on.
- The game mounts containers when it starts and holds the files while it runs: a running game keeps the old one (and
  crashes again) until it is closed. A container put in `Content\Paks\~mods` by hand, to try one before it ships,
  goes out by deleting `CyrodiilRP_P.*` there; the launcher's copy in `~OblivionMp` comes back at every join until
  `mod/paks` changes on the server.
- A container is tried by hand in `~mods` first, and checked offline before that (above): once in `mod/paks` on the
  server, it reaches every player who joins.
