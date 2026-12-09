# Clearing the ground

## 1. What it is

Once an hour the items players dropped are cleared from the ground, everywhere, after a warning in everyone's chat. A
player drops things mostly to make room for something better, so what is left lying is litter: it costs the server and
every player near it, and a custom item nobody holds any more can later be freed.

## 2. Rules (as the player sees them)

- **The warnings.** A system line in everyone's chat 60 s and 10 s before (`ground.warnSeconds`): "Items lying on the
  ground will be cleared in 60 seconds." Whoever wants something back picks it up in time.
- **The clearing.** Every `ground.clearEveryMinutes` (60 by default), counted from the server's start, every item a
  player dropped goes, in every dimension, whoever stands near it, and the chat says so.
- **What stays.** The world's own items: those the server seeded from the game files (they respawn as before), the
  persistent ones and any of the game files' own. Only what the server made for a drop goes
  (`GroundClearingRules.IsLeftByPlayer`).
- Notebooks and other custom items on the ground go too. The warning covers them.
- `ground.clearEveryMinutes` 0: the ground is never cleared.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| The round's timer | The warnings, then the clearing, then the next round | `Ground/GroundClearing.cs` |
| `/aclear` (staff, administrators) | The same clearing at once, without the warnings, with its chat line, the count told to the staff member and audited; the round goes on as it was | `Ground/GroundClearing.cs` |
| `ground` in `server/config.json` | How often and when the warnings come, checked at start | `GroundSettings.cs` |

## 4. How it works

`GroundClearing` turns the settings into one round of steps (`GroundClearingRules.RoundOf`: the warnings, the longest
first, then the clearing at the round's end) and runs each with `Timers.RunAfter` under the name `ground.clear`. The
clearing step deletes the matching `DroppedItem` entities in one pass and starts the next round. A drop has a ref id
from `ServerRefIds` (`ServerRefIds.IsServerMade`), the game's own world does not, and seeded or persistent items say
so on `SeedOrigin`. Nothing is kept between rounds, so a restart starts a new hour.
