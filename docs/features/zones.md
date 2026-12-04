# Level zones v2.3

Zones decide how strong the world is, whatever the player's level. A character levels exactly as in single player,
through its skills. A zone picks which creatures its spawners roll and how tough they are, so a level 3 who runs deep
into the Great Forest meets trolls and spriggans. That keeps players progressing through Cyrodiil in order instead of
spreading over it at once. Levels are Oblivion's own character levels. The map and the decisions behind it are in
`renders/cyrodiil-zones` (v2.3, Pete, 30 Nov 2026).

Borders come from the game's regions in the CC0 [OB:MP asset catalog](https://catalog.obmp.readym.io/). The road from
the Imperial City to Cheydinhal keeps its hand-drawn corridor. Creature data comes from the game's own leveled lists
and placed references (`Oblivion.esm` of Oblivion Remastered), read through the catalog.

`/zone` names the current zone and its level range, or that it is a safe road.

The zone's name with its levels is always on screen, in the player's language (`ui/zone`, `ZoneOverlay`). On entering
a zone, on joining and on walking out of a house it stands low in the middle for ten seconds, twice the size of the
game's own message and in the zone's colour on the map (`color` of the zone, `#rrggbb`; a zone without one stays
plain). Then it glides to the top of the screen, right over the compass, where it stays at three quarters of the size of the game's own message, in the plain colour.
The face is Kingthings Petrock, which stands in for the game's own. The server checks once a second.
Outside, a character's zone is that of the cell it stands in by its position, not of the cell its client last
reported, which stays behind when the server moves a character far.
Where no zone is (a house) the name goes, and it comes back as on entering.

`/azone` requires the staff permission `azone` and duty. It reports the area, cell, zone, cell level, session level and, per spawner, its reference, level offset, the
leveled list it rolls now and its state. The LevelZones migration grants `azone` to administrators.

## Zones

| Id | Levels | Mode | Origin, radius | Health / damage | Spawns | Source |
|---|---|---|---|---|---|---|
| `imperial-city` | 1-2 | Fixed | | 1 / 1 | | City island and districts |
| `blue-road` | 1-3 | Gradient | [27,22], 14 | 1 / 1 | deer only, 4 Legion guards | Corridor |
| `imperial-sewers` | 8-10 | Fixed | | 3 / 3 | all kept | 21 interior cells |
| `cheydinhal` | 1-7 | Gradient | [28,22], 16 | 1 / 1 | | Nibenay Basin 01-03, Jerall 04-06 |
| `nibenay` | 8-10 | Gradient | [26,-4], 28 | 1.1 / 1.1 | | Nibenay Basin 04-06 |
| `heartlands` | 1-3 | Gradient | [4,15], 12 | 1 / 1 | | Heartlands01 |
| `blackwood` | 11-13 | Gradient | [16,-15], 20 | 1.25 / 1.25 | | Blackwood 01-04 |
| `jerall` | 11-13 | Gradient | [6,29], 20 | 1.25 / 1.25 | | Jerall Valus 01-03 |
| `great-forest` | 11-13 | Gradient | [0,15], 25 | 1.25 / 1.25 | | Great Forest 01-06 |
| `colovian-highlands` | 14-17 | Gradient | [-17,23], 25 | 1.4 / 1.4 | | Colovian Highlands 01-04 |
| `west-weald` | 14-17 | Gradient | [-3,0], 22 | 1.4 / 1.4 | | West Weald 01-03, 03A, 03B |
| `kvatch` | 14-17 | Gradient | [-30,-2], 12 | 1.4 / 1.4 | | KvatchRegion |
| `gold-coast` | 18+ | ScalesAbove | | 1.6 / 1.6 | | Gold Coast 01-03 |
| `shivering-isles` | 20+ | ScalesAbove | | band | | No world spaces named yet |
| `oblivion` | party | PartyLowest | | 1 / 1 | | 11 Oblivion world spaces |

Entries ending in `-fallback` are the earlier rectangles and fill gaps between the regions with the same settings.
The first matching entry wins. Heartlands (1-3) meets the Great Forest (11-13) and Cheydinhal (1-7) meets the Jerall
Mountains (11-13) on purpose: those hard borders are the wall. [zone-places.md](zone-places.md) lists the cells and
entrances per zone and the level of each sewer section.

| Mode | Cell level |
|---|---|
| `Fixed` | A stable hash picks a level from `minLevel` to `maxLevel`: unsigned 32-bit `x * 73856093 XOR y * 19349663`, modulo the range. An interior hashes its cell form id as `x` with `y = 0`. |
| `Gradient` | `minLevel + round((maxLevel - minLevel) * clamp(distance(cell, origin) / radius, 0, 1))`, in cells, halves away from zero. |
| `ScalesAbove` | The greater of `minLevel` and the lowest level among the players in the cell and their parties. |
| `PartyLowest` | The lowest level among the players in the cell and their parties. |

Player levels in the last two modes are the characters' own Oblivion levels. Without a player the level is 1.

## What spawns

All of it runs on the server before the SDK's respawn pass, from `ZoneSpawns`:

1. **Roll level.** Every spawner in a zone rolls its leveled list at the cell's level (`LevelOffset = cell level -
   session level`). The game's rule then picks from the entries at or below that level, at most 8 below the highest
   (`iLevCreaLevelDifferenceMax`), so a level 13 cell rolls trolls and spriggans where a level 3 one rolls wolves.
2. **List swaps** (`zones.lists`). Some of the game's lists keep weak animals at any level: valley and farm lists keep
   rats, mountain lists keep deer and wolves until 12. From a zone level on, a spawner of such a list rolls a stronger
   list instead, for `share` of the spawners picked by their reference (the same every restart). A list can have a
   swap at more than one level: the one with the highest level the zone reaches is used. Shipped, from 8: valley,
   farmland, plains and hills lists become the wilderness forest list; half of the mountain and highland lists and a
   third of the forest and swamp lists become the mythic enemy list (`LL1MythicEnemy100`); rats and mud crabs
   (`LL0NuissanceBeast100`) become the mythic enemy list. From 11 all of those land lists, road variants too, become
   the mythic enemy list for every spawner. The original list comes back if the zone changes. A zone with
   `"removeWeak": false` (the sewers) swaps nothing and rolls the game's own lists.
3. **Removal** (`zones.remove`). A creature a spawner rolled is deleted at once in a zone from its level: rats, mud
   crabs, wolves, imps, slaughterfish and basic goblins from 8, timber wolves, boars, dogs and goblin skirmishers
   from 11. Deer stay as game. A zone with `"removeWeak": false` keeps everything (the sewers).
4. **Kept lists** (`zones.keepLists`). The shore lists (`LL0WaterShallow*`, mud crabs) and the deep water lists
   (`LL0WaterDeep*`, slaughterfish) roll the game's creatures in every zone: no swap and no removal, so the shores
   stay safe enough to fish and settle. Those creatures still take the zone's health and damage.
5. **No empty spawns** (`zones.refill`). A spawner whose roll left no creature, by its list's chance of none or
   because all of it was removed, rolls again within a second from the refill list (`LL1MythicEnemy100`) at the same
   level, up to `tries` (10) times, then keeps its usual list for the next reset. A kept list and the sewers roll
   their own list again. Only a roll of the same tick is looked at: a spawner whose creature a player killed stays
   empty until its cell resets, and so does one the SDK reset and rolled within one tick.
6. **Zone lists** (`zones.ownLists`, a zone's `list`). A zone can name a leveled list of the mode's own. There a
   spawner of a list the swaps name (the game's wilderness and road lists), at any zone level, and one that rolls
   again, rolls the zone's list instead. Lairs, camps, shores and deep water keep the game's lists. Every zone with
   wilderness ships one, with about twice the kinds the game rolls there:
   - 1 to 3 (Heartlands, the Imperial City's shore): wolf, rat, goblin, deer, mud crab, skeleton, imp, zombie and
     stunted scamp.
   - 1 to 7 (Cheydinhal): the same, then timber wolf and goblin skirmisher from 4, boar from 5, skeleton guardian
     from 6, black bear from 7.
   - 8 to 10 (Nibenay Valley): troll, timber wolf, boar, black bear, goblin berserker, skeleton guardian, deer,
     headless zombie, scamp, clannfear runt, flame atronach from 9, mountain lion from 10.
   - 11 to 13 (Great Forest, Jerall Mountains, Blackwood): troll, spriggan, mountain lion (and swamp troll in
     Blackwood), black bear, goblin berserker, skeleton hero, headless zombie, flame atronach, will-o-the-wisp,
     clannfear, from 12 minotaur and a rare Faded Wraith or Goblin Shaman, in Jerall a frost atronach from 13.
   - 14 to 17 (Colovian Highlands, Kvatch, West Weald): the mythic enemy list 12 times, mountain lion, brown bear,
     clannfear, frost atronach, daedroth, dread zombie, from 15 ogre, land dreugh, skeleton champion and goblin
     warlord, from 16 spider daedra and wraith, from 17 storm atronach.
   - 18 and up (Gold Coast): ogre, land dreugh, brown bear, mountain lion, minotaur, minotaur lord, goblin warlord,
     spriggan, storm atronach, spider daedra, from 20 xivilai.

   Ghosts, wisps and wraiths take no harm from plain weapons: no list below 11 holds one, and above they stay few.
   An entry is picked from those at or below the cell's level and at most 8 below it, so the mythic entries sit at 9.
7. **Safe zones.** A zone with `"spawns": false` never rolls: its spawners are marked spawned with nothing in them,
   and creatures left there from before are deleted. Its `fauna` can still let harmless game through: `share` of the
   spawners of the lists in `from`, picked by their reference, roll `list` instead, without a companion. Shipped on the
   road: half of the land spawners (9 of 18) roll the game's deer list (`LL0Deer100`, one to three deer a roll). The
   bandit and water spawners of the road stay empty.
8. **Companions** (`zones.companions`). Every creature a spawner rolls gets one companion, made in the tick of the
   roll, 2.5 m beside the creature the game placed and at its height, in a zone or outside one. Who it is:
   - a creature of `alone` (trolls, ogres, minotaurs, land dreughs): nobody;
   - a person of the game's leveled lists (bandit, marauder, conjurer, necromancer, vampire): the spawner's list is
     rolled up to 24 times for a person of another race or sex, or else another person (a list of one race and
     sex has no other look). Nobody if it gives none.
     Race and sex come from `Zones/game-people.json`, because the server's templates carry neither;
   - a creature the zone's own list rolled, unless it is an animal of `pairs`: that list is rolled up to 24 times for
     another kind that is no animal of `pairs`. One more of the same form if it gives none;
   - anything else (an animal of `pairs`, a lair's or a shore's creature, a dungeon's): one more of the same form
     with the same items.

   A companion of another form gets the items the SDK gives a creature it rolls itself: those of its template, the
   leveled ones rolled. `"enabled": false` turns companions off.
9. **Safe places** (`zones.safePlaces`, `ZoneHomes`). The server keeps each character's spawn point on the place it
   comes back at after dying: the nearest safe place that lies in a zone beginning at or below the character's
   level, so nobody comes back among creatures above them. The places are villages, inns and the stables at a
   city's gate, all in the outside world. Inside a cave or a house the distance counts from the last spot
   outside. `zones.fixedSafePlace` names one place for everybody instead.

Spawned creatures keep the level their spawner rolled (`ZoneSpawnCorrections`), also after respawns.

### Lists the server knows

The server has no leveled creature lists of its own: a client reports the lists of the cells it loads, and a spawner
sent to a list nobody reported yet rolls nothing (`leveled list ... is unknown` in the server's log). So
`ZoneListSeeder` creates the lists the zones roll itself, every five seconds where one is missing: the game's lists
the swaps and the refill lead to, with the lists they nest (`Zones/game-lists.json`, built into the server), and
`zones.ownLists`. A list of the game's that the server already holds is left alone. A list of the mode's own is
written again when the config changed it. The world's save keeps them. `"registerLists": false` turns it off, and
then a zone's own list rolls nothing, because no client can report it.

```powershell
python tools/generate-zone-lists.py "D:\AI Projects\library\obmp-catalog\loot.json.gz" --check
python tools/generate-zone-lists.py "D:\AI Projects\library\obmp-catalog\loot.json.gz" --write
python -m unittest discover -s tools -p "test_generate_zone_lists.py"
```

Run `--write` after a change of a swap's target, the refill list or a nested list of `zones.ownLists`.

The people of the game's leveled lists come the same way:

```powershell
python tools/generate-zone-people.py "D:\AI Projects\library\obmp-catalog\loot.json.gz" "D:\AI Projects\library\obmp-catalog\npcs.json.gz" --check
```

## How tough

`ZoneDamage` changes damage between a player and a creature in the Filter stage of `HealthChangedEvent`. Damage
to a creature is divided by `npcHealth * (1 + groupHealthPerPlayer * (players in its cell - 1))`, and the creature's
hits on a player are multiplied by `npcDamage`. The player's own level plays no part. Unset strengths follow the zone's
`minLevel`: 1 below 8, 1.1 from 8, 1.25 from 11, 1.4 from 14 and 1.6 from 18. `groupHealthPerPlayer` is 0.6.

`zones.fixedStrength` covers the creatures the game placed by hand rather than through a spawner (the `ACRE`
references of `Oblivion.esm`): in zones from level 8, the listed hostile ones (dogs, rats, skeletons, zombies, goblins,
slaughterfish, mountain lions, will-o-the-wisps, ogres) take 1.5 times the health and 2 times the damage on top of
the zone's.
Horses, sheep, deer and cattle are not listed. The single-player quests are not in the multiplayer SDK, so quest
creatures are treated like any other.

## Imperial City Sewers, 8-10

An early-mid dungeon in the spirit of WoW's Stockade: the game's own sewer creatures, three times as tough
(`npcHealth` and `npcDamage` 3) and nothing removed. From the game file: bandits and their dogs in the Market District
and the north tunnels, goblins (a goblin boss at Talos Plaza) in the Temple District, Talos Plaza and Elven Gardens,
vampires and their beasts under the Arena and the Palace, undead in the Thieves Guild ruins (Old Way, Lost Catacombs,
Hall of Epochs), and rats, mud crabs and slaughterfish in the water everywhere. Each of the 21 sections has its own
level from 8 to 10 by the `Fixed` rule.

## Legion guards on the safe road

`ZoneGuards` stands one `ImperialLegionSoldier` (`0018B118`) per entry of `zones.patrols`, at level 15, in Legion
cuirass, greaves, boots, gauntlets, helmet and shield with a steel longsword. The four shipped guards are evenly
spaced from the Imperial City to Cheydinhal, at the places of four of the road's former spawners, each wandering around
its spot inside its own cell. Each guard has its own origin (`0xFFFFFFE0` and up, see `ZoneGuards.FirstOrigin`), so the
cell's save keeps it and the server finds it again. A missing or dead guard is stood anew within five seconds once a
client masters its cell.

## Configuration

`zones` in the mod's `server/config.json`: `enabled`, `companions`, `safePlaces`, `groupHealthPerPlayer`, `lists`, `remove`, `keepLists`,
`refill`, `ownLists`, `registerLists`, `fixedStrength`, `patrols` and `entries`. Edit the deployed config and restart to tune it without a build.
Startup refuses a form id that is not hex, a share outside (0, 1], a refill with tries but no list or with more than
10 tries, an own list with an id below `FF000000`, without entries or with a weight outside 1 to 64, a zone whose
`list` is not one of `ownLists` or has no entry at the zone's lowest level, a non-positive multiplier, a patrol without a cell, position or radius, an interior zone with `Gradient`,
and zones without both names.

Each entry has `id`, `name` (`en`, `pl`), `minLevel`, `maxLevel`, `mode`, `shapes`, `areas` and optionally
`interiors`, `origin`, `radius`, `npcHealth`, `npcDamage`, `spawns` (default true), `removeWeak` (default true)
and `list`.
Shapes are polygons of `[x, y]` Tamriel cells of 4096 game units, edges included. `areas` match named exterior world
spaces by editor name. `interiors` match interior cells by form id in hex.

### Reproduce the catalog import

```powershell
python tools/generate-zone-regions.py "D:\AI Projects\library\obmp-catalog\weather.json.gz" "D:\AI Projects\library\obmp-catalog\places.json.gz" --check
python tools/generate-zone-regions.py "D:\AI Projects\library\obmp-catalog\weather.json.gz" "D:\AI Projects\library\obmp-catalog\places.json.gz" --write
python -m unittest discover -s tools -p "test_generate_zone_regions.py"
```

`--write` updates only the shipped entries' shapes, areas and sewer interiors and `docs/features/zone-places.md`;
levels, strengths and the other `zones` settings stay as written.

## Not verified in game

- That spawners roll the swapped list and level, and that an empty spawner rolls again and fills.
- That a list the server created, of the game's or of the mode's own, rolls creatures as one a client reported does.
- The level of the creatures the game scales to the player (Swamp Troll, Goblin Shaman, Goblin Warlord): whether they
  take the level their spawner rolled. Swamp Troll carries a script of a Fighters Guild quest.
- A spawner saved while it held a swapped list: after a restart the list it holds is taken for its own. In a zone
  with a list of its own it rolls that list all the same. Elsewhere it keeps the swapped list.
- That the damage multipliers are felt in combat, for creatures and for players.
- How the guards stand and wander: a server-made NPC has so far only been tested wandering in place (traders).
- The interior area naming of the sewers (`L_PersistentDungeon-<form id>`): check with `/azone` in the sewers.

PL: Strefy decydują, jak silny jest świat, niezależnie od poziomu gracza. Postać leveluje się jak w singlu. Strefa
wybiera, co losują spawnery (poziom losowania, podmiana słabych list, od 11 wszystkie lądowe listy na mythic, w strefach
11-17 własna lista strefy z kilkoma rzadkimi stworami, listy tworzone przez serwer bez czekania na klienta, usuwanie
słabych stworów od poziomu 8 i 11, brzegi i głęboka woda bez zmian, pusty spawn losuje ponownie) i jak wytrzymałe są
potwory. Droga Imperial City - Cheydinhal jest bezpieczna i ma czterech strażników Legionu. Kanały to
dungeon 8-10 z potworami z gry, trzy razy mocniejszymi.
