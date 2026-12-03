# Dungeons (prototype without instances)

A dungeon is every interior with a spawner in it that no level zone claims: caves, ruins, forts, mines. Oblivion
gates are their own world spaces, not interiors, and are no dungeons here.

This prototype makes no copies of a dungeon (SDK 1.3 has dimensions for that, not used here yet), so there is one copy
of each dungeon, in the main dimension, and everyone who walks in shares it. What a run does:

- **Run.** The first character in starts the run. The whole party of that character counts, in or out. Anyone else
  who walks in is counted too. The count and the level only grow.
- **Level.** Creatures are at the level of the highest character counted (`ZoneResolver.Resolve` answers with the
  run's level, so spawners roll at it).
- **Health and damage.** `ZoneDamage` changes hits between a player and a creature: the creature's health is
  `healthPerPlayer` (1.5) times the count, its damage `damagePerPlayer` (1.5) times the count but never past
  `mostDamage` (2.5).
- **Fresh start.** Every run starts with `SessionRespawn.RespawnNow` on the dungeon's cell: creatures, loot, plants,
  doors. The zones' respawn timer skips a dungeon with a run; the SDK's own cell respawn (72 game hours) still applies.
- **End.** The run is over when the last one is out. Walking out ends a character's part at once. A character that
  dropped or died is awaited for `graceSeconds` (300).
- **Party.** Nobody joins a party while one of it, or the one asked, is counted in a run. Leaving is allowed.

Settings: `dungeons` in `server/config.json` (`enabled`, `healthPerPlayer`, `damagePerPlayer`, `mostDamage`,
`graceSeconds`, `exclude`, `logHits`). The log lines start with `dungeons.run` and `dungeons.hit`.

## What it cannot do without instances

- Two groups in the same dungeon share one copy and count as one run.
- A character that left can walk back in while the run goes on.
- A dungeon of several interiors is a run per interior: walking back up starts a new run on the upper level.

## Not confirmed in game

Everything: that the reset on entering is not seen, that spawners roll at the run's level, that the multipliers are
felt, that spells and damage over time are reported with their attacker.
