# Dungeons

A dungeon is every interior with a spawner in it that no level zone claims: caves, ruins, forts, mines. Oblivion
gates are their own world spaces, not interiors, and are no dungeons here.

## `dungeons-copies` A copy of its own

Every run goes on in a copy of the dungeon, a dimension of the SDK (`IDimensions`) over the dungeon's interior,
filled anew from the game when it is made. A copy is a persistent dimension with a name of its own
(`cyrodiilrp-dungeon-<area>-<id>`), so a level nobody stands in is saved by the relay and comes back as it was left; its
save stays in the server's world folder after the run, as the relay offers no way to delete one:

- **A party** gets a copy of its own. The whole party of the one who starts it counts, in or out.
- **Everyone without a party** shares one copy of each dungeon, so strangers inside can meet and team up.
- **Deeper levels** are copies of their own under the level above. A door from inside a run to another interior leads
  into the run's copy of it, made the first time someone goes down. Back up, the door leads into the run's copy of the
  level above. Out to the world, into the world everyone shares.

The copy is chosen on the server before the player's game takes the door (`LoadDoorRequestedEvent`, the SDK's load
door hook), so the player loads straight into it.

## `dungeons-known` Which interiors are dungeons

The server learns them as players reach them: the first time anyone enters an interior with spawners in it, it is
kept as a dungeon in the database (`known_dungeons`). That first entry ever happens in the world everyone shares, and
so does one that does not go through a door the server sees (a reconnect inside one): reloading the player into a copy
would put them at their spawn point, as every world load does. Every later entry through the door goes into a copy.

## `dungeons-run` A run

- **Run.** It starts when its copy is made, and counts everyone who enters any of its levels. The count and the level
  only grow.
- **Level.** Creatures are at the level of the highest character counted (`ZoneResolver.Resolve` answers with the
  run's level, so spawners roll at it).
- **Health and damage.** `ZoneDamage` changes hits between a player and a creature: the creature's health is
  `healthPerPlayer` (1.5) times the count, its damage `damagePerPlayer` (1.5) times the count but never past
  `mostDamage` (2.5).
- **End.** The run is over when the last one is out of every level. Walking out ends a character's part at once. A
  character that dropped or died is awaited for `graceSeconds` (300), and one on the way in for 60 seconds of loading.
  Then the copy goes, deepest level first, and with it whatever was dropped in it.
- **Party.** Nobody joins a party while one of it, or the one asked, is counted in a run. Leaving is allowed: one who
  left comes back into the run that still counts them.
- **Delve chest.** It belongs to the run's entrance level (`docs/features/delve-chest.md`).

Settings: `dungeons` in `server/config.json` (`enabled`, `healthPerPlayer`, `damagePerPlayer`, `mostDamage`,
`graceSeconds`, `exclude`, `logHits`). The log lines start with `dungeons.run`, `dungeons.known` and `dungeons.hit`.

## `dungeons-unchecked` Not confirmed in game

Everything about the copies: going in through a door, two parties in one dungeon apart,
players without a party together, levels down and back up, the copy going once the run is over, and an item dropped in
one run gone in the next.
