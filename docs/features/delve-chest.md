# Delve chest

## 1. What it is

The reward of a dungeon run (`docs/features/dungeons.md`): a chest that drops where the run's last creature fell,
holding the spoils of the delve. Each character the run counts takes a share of their own from it,
once, straight into their pack, with the goodie box's show and card. Nobody can take another's share, so a whole party
can stand round the chest.

## 2. Rules (as the player sees them)

- **The chest.** There is no chest while the run's creatures live. When the last one dies, a chest (the game's
  upper class chest) appears on the floor where it fell, holding one item: **Spoils of the Delve**
  (`delve.tokenName`). It is the game's own object, so it never moves, and everyone sees it in the same place.
  Characters walk through it, so one in a narrow corridor never blocks the way.
  It waits for the corpse to come to rest (up to 5 s for one rolling or falling). Where the corpse was thrown far (more than 3 m from where the creature last stood alive) or fell more than 1.5 m below
  it, off a ledge, into a crack, a chasm or lava, the chest stands where the creature last stood instead. A run whose creatures
  never showed gets its chest at one of its characters after `delve.openAfterSeconds` (120).
- **The tier.** Each chest is a Standard, an Epic or a Legendary one, rolled once when the run is set up. The run belongs
  to the zone its interior lies in (the Imperial City Sewers), else to the zone its characters last stood in outside
  (most of them, the first named on a tie). A zone that fills the gaps between the regions (`jerall-fallback`) counts
  as its region. The zone's band of levels decides the odds of Standard, Epic and Legendary:

  | Band | Levels | Zones | Odds |
  |---|---|---|---|
  | low | 1-7 | the Imperial City, the Blue Road, the Heartlands, Cheydinhal, and any other (default) | 80/17/3 |
  | mid | 8-10 | Nibenay, the Imperial City Sewers | 70/24/6 |
  | high | 11-13 | Blackwood, the Jerall Mountains, the Great Forest | 60/30/10 |
  | veteran | 14-17 | the Colovian Highlands, the West Weald, Kvatch | 50/36/14 |
  | elite | 18+ | the Gold Coast, the Shivering Isles | 40/42/18 |

  Each band has a table per tier (`low-standard` to `elite-legendary`). Standard gives the band's own materials,
  Epic one step up and Legendary two, following the game's own dungeon loot by level (steel from 4, silver 6,
  dwarven 8, elven 11, glass 14, ebony 18, daedric 22), and the same for potions, soul gems, gems, jewellery and
  arrows. Enchanted gear and jewellery come from the game's own leveled lists, so each one rolls any enchanted elven
  weapon, say, rather than one picked by hand.
- **The mark.** Once it stands, everyone inside the run sees a glow over the reward chest by its tier: a soft blue haze (Standard),
  a violet glow of sparks and rays (Epic) or a golden orb in a cloud of motes (Legendary). Its crosshair reads "Dungeon Chest",
  "Epic Dungeon Chest" or "Legendary Dungeon Chest", from then until they took their share or left the run. It is an effect in the world, so
  walls hide it like anything else. The crosshair is renamed by the chest's base form, so another empty upper class
  chest reads "Dungeon Chest" too meanwhile.
- **The progress.** Everyone inside the run who has not taken their share sees a small plate at the bottom in the
  middle, just over the game's health bar: "Creatures slain: 3 / 12" over a bar in the colour of the chest's glow,
  counting the creatures the dungeon's spawners rolled for the run, then "Dungeon clear: the chest is open" with the
  bar full. Before any creature shows it reads "Clear the dungeon to open its chest". It fades in when the count changes and fades out after 6 s with no
  change (10 s after the clear). Taking the share or leaving the run takes it down. It never takes a click.
- **When it drops**, a show by its tier plays on it (Uncommon, Rare or Legendary) for everyone inside, and they read:
  "The last creature fell, and the spoils of the delve with it."
- **A share each.** The chest never opens: opening it closes its window at once, and the Spoils of the Delve in it
  stay for the others. Each character the run counts gets `delve.prizesEach` (3) prizes of its tier's table as they
  open it, one more from an Epic chest
  and two more from a Legendary one (3, 4, 5), into the pack, with
  the show and the card (titled "Spoils of the Delve"). A second try says the share was taken; someone the run does not
  count is told the spoils are not theirs.
- A character who came in after the clear still gets a share if the run counts them, as the run counts them for its
  level and its strength.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| A run's refill, then each second | The run set up and followed until cleared, then the chest made at the last kill | `Dungeons/DelveChests.cs` |
| The RPC `DelveRestFound` from the game asked | Where the chest lies under the spot, and its tilt | `Dungeons/DelveChests.cs`, client `Goodies/DelveRests.cs` |
| Opening the chest | Refused, and a share for the one who opened it | `Dungeons/DelveChests.cs`, `Goodies/LootRewards.cs` |
| `/adelve <tier>` (staff) | The tier of the chest of the run the staff member is in, before or after it drops, the shares given back, everyone marked again | `Dungeons/DelveCommands.cs` |
| `delve` in `server/config.json` | On or off, the token's name, prizes each, the wait, the tables and each zone's odds, checked at start; without tables and zones the mode's own (`Dungeons/delve-loot.json`) | `DelveSettings.cs` |

## 4. How it works


- **Following the runs.** `DelveChests` reads `DungeonRunRegistry` each second, so the dungeons' own code is
  untouched: a run that was set to fill anew (`IsReset`) gets an entry in `DelveChestRegistry` until the run ends.
- **Setting it up.** The run's refill is rolled by the SDK on its next update, so the run is set up 2 s later: the tier
  rolled, and a chest of an earlier run still in the interior's save (a server-made ref of the chest's base form,
  `000086C5` `ChestClutterUpper02Empty`, which holds nothing of its own) taken away.
- **The tier.** Each second `DelveChests` notes the zone (`ZoneResolver`) of every player standing outside. A run takes
  the zone of its interior cell if one has it, else `DelveTierRules.ZoneOf` the zones its characters last stood in when
  it begins, and the setup rolls `DelveTierRules.Pick` on that zone's odds (`DelveSettings.OddsFor`: `x-fallback` as
  `x`, the default zone for none or an unknown one). The tables and odds ship in `Dungeons/delve-loot.json`
  (`DelveLoots`), read as the server reads its config; a line naming a list is rolled as in `goodie-box.md`.
- **Cleared.** The spawners' creatures of the interior (`Npc` with a `SpawnerRefId`) are counted each second, and
  where each one alive stands is kept (`DelveChest.Alive`). Once one was seen alive and none is,
  `DelveChestRules.IsCleared` holds.
- **The last kill.** `DelveChestRules.LastKill` takes the creatures alive at the last look and not now, the one
  that stood nearest a character of the run when several died in the same second, and where it last stood alive
  (`DelveKill`). The chest is then `Settling`: its corpse is looked at each second until it moved no more than
  `MostStillMove` (10) since the last look, or for 5 s, as a body falling off a ledge is still in the air a second
  after the kill. `SpotOf` then takes the corpse, or where it last stood alive when the corpse lies more than
  `MostCorpseDrift` (300) from there or `MostCorpseFall` (150) below it. A corpse gone has the chest where it stood.
  Positions are a character's capsule middle, in centimetres.
- **The floor.** The server cannot see the dungeon's floor, so the character of the run nearest the spot is asked
  (RPC `DelveFindRest`): its game drops the chest's box (`ILocalProps.FindPreciseRest`) from 120 over the spot, at most
  400 down, and answers `DelveRestFound` with where it lies and its pitch and roll for the yaw the chest stands at.
  Only the ground holds it up (the landscape, floors, walls and rocks, interiors too): bodies and the weapons the dead
  dropped do not, so it never hangs on them. Each bottom corner is let down to the ground and the chest tilted to the
  plane they reach, on ground leaning at most `MostTilt` (45 degrees, as a dungeon's ramps lean), so it lies flat on a slope and does not hang
  off a step. With no such rest under the spot, the game tries 8 spots `LookAround` (75) around it, a step off a wall
  the chest's box starts inside or off ground too steep, and then the spot and those around it again with the box laid
  level on whatever ground is there (`ILocalProps.FindRest`), which a steep slope or a body may hold up. A rest within
  `MostRestDrift` (125) across and the drop, the tilt within the most, is taken (`IsRestOf`). A refusal, an answer out
  of place or none in 3 s has the game asked again under where the creature stood (`DelveRestTry`), and failing that
  too the chest stands at `FallbackRest`, level where it stood, with a warning in the log: lower, it went under a
  slope's ground.
- **The chest.** `entities.Create<Container>` in the interior cell under a `ServerRefIds` ref id, turned by a random
  yaw (the entity's `Rotation` is the yaw less 90, as building's objects) and tilted by its `Pitch` and `Roll` (the
  platform spawns furniture, containers, doors and activators tilted, characters and plants always upright), with the token (`cyrodiilrp.delve_spoils`,
  the goodie box's look, worth nothing) in its `ContainerItems`, and `IsPassable` set (the SDK's `CharacterCollision`
  on a container, server-authoritative and saved: each client's game has the chest's components ignore the engine's
  Pawn channel, so the look trace still finds it and it opens). It goes when the run ends; one whose interior is not
  loaded then stays in the interior's save until the next run there sets up.
- **The share.** Opening a container is a request (`ContainerOpenEvent`), so `DelveChests.ClaimShare` cancels every
  opening of a delve chest (`ContainerOpenReject.Refused`), and a character the run `Holds` and has not claimed is
  marked claimed and given their prizes through `LootRewards`, as a goodie box gives. The menu shows the chest's
  things until the refusal comes, so the token keeps it from looking empty, and taking it (`ItemTransferEvent`) is
  always cancelled, as is a player's take of a stray token from a body or the ground. The game's own people take from
  containers too, and their inventories reach the server only as whole lists, so while the chest stands `DelveChests`
  takes the token back from any NPC of the interior each second.
- **The mark** is the RPC `DelveMark` (the chest's point, `Open` or `Gone`, its `DelveTier`, its base form and its name
  in the player's language) to each character inside who has not taken their share and whose game does not show it as it
  stands, kept in the chest's `Marked`: new in the run, back from a load (which takes every effect) and everyone again
  once it stands. Before that only the progress is sent, kept in `Marked` the same way. `Gone` goes to one who took their share or left, and to everyone marked when the run ends. The client
  plays the tier's glow (`NS_Dynamic_GlowingArwelkyCluster_02`, `NS_Static_FocusCristal`,
  `NS_Willothewisp_Idle`) 40 units over the chest and renames its base form with `ICrosshair`
  (`Goodies/DelveMarks.cs`), and undoes both on `Gone`. With each mark, and to every marked character when the count of
  creatures slain changes, goes the RPC `DelveProgress` (a `DelveBanner` by name, the creatures slain and in all, the
  tier by name, `DelveChestRules.BannerOf`). The client's `DelveOverlay` shows it on the page `ui/delve`, which writes
  the line in the player's language, and hides it on `Gone`. The game's own outline on what can be taken is drawn only under
  the crosshair, and the SDK offers no lasting outline.
- **No chest per player.** A container's contents are one list for everyone near, so nobody is shown a chest of their
  own; the share in the pack does what a private chest would.

## In a run's copy

Each run is in a copy of its own (`docs/features/dungeons.md`), so each run has a chest of its own. A run that goes
down to deeper levels still has one chest, on its entrance level: it counts that level's creatures and drops at that
level's last kill.

## Not confirmed in game

Everything: that the chest is walk-through yet still opens, that a container the server makes in a dungeon shows for every player and opens, that `FindRest` finds a
dungeon's floor with the chest's form asset (a corpse under the spot may hold the chest up until it goes), that the
creature count sees the run's creatures and the corpse's position is where it lies, and how the glows look.
