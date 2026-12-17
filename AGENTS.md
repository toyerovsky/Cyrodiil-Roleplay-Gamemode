# Cyrodiil RP: context and instructions for agents

The instructions apply to the whole repository. Before a change, read the description below and the docs for the task.

## What the project is

**Cyrodiil RP is a roleplay mode for OblivionMP**, multiplayer Oblivion on the ReadyM platform. A player makes a
character of their own, a resident of Cyrodiil, and plays it among other players. The mode is a server mod with a
client half (`client/`) and a server half (`server/`), built on the platform's SDK 1.0.

- **A character instead of an account:** the mode's form gives the first name and surname, the game's creator the
  look. The name is unique on the server.
- **Welcome screen:** every visit starts with it: the account's character (last played, time played) and Play, an
  empty slot with New character, the second slot locked until the platform keeps a game save per character. For now
  one character per account, so that nobody gains anything from the save.
- **RP chat:** speech in range, `/me` (also over the character's head), `/do`, shout, whisper, rolls, local and
  global OOC, private messages. In-character lines name the speaker as the reader knows them (see the lore card).
- **Names over heads:** drawn by the mode: the character's name to those who know it, the race to strangers (see the
  lore card), `[Staff]` in another colour on duty, `[AFK]` in grey after a few still minutes or `/afk` (until the
  player moves, turns or writes, with a screen that asks first, see `docs/features/away.md`), and `...` after the name
  while they write in the chat.
- **Guides:** a card over the screen the first time a player meets a window of the mode, once an account, and a welcome
  card with the keys at the first entry. See `docs/features/guides.md`.
- **Interaction wheels:** G opens the actions of your own character, H the actions towards the player in front of
  you. A wheel of more than eight turns its pages with the wedges either side of twelve, Q and E or the mouse wheel.
- **Emotes:** Emotes on the G wheel opens a wheel of every emote of the Emotes mod (`mods/Emotes`), Stop first: the
  game's own idles and any another mod registers through its `IEmotes`.
- **Party:** an invitation from the H wheel, taken up with Y from the card at the top of the screen (N declines), a
  leader, kicking, leaving from the G wheel, the `/p` chat, a panel of the members on screen with their health and
  distance. Members take no harm from each other.
- **Factions:** lasting organisations of characters of a kind picked at founding (merchants', adventurers',
  craftsmen's or wizards' guild, or a society, each with room for perks of its own), with ranks of their own, a chat
  (`/f`) and a tab in the F10 menu. See `docs/features/factions.md`.
- **Trader:** an NPC placed with the staff command `/anpc here trader <shop>`, without the game's services (the
  game's trading and rooms do not apply to it). Its window is a shop with the game's icons: food, drinks, clothes,
  potions, tools, weapons, armour, books (`general`), or planks, stone bricks and iron ore for building (`builder`). It
  only sells. It takes no harm. The crosshair names it, as every person of the mode, by what it does.
- **Talking to the mode's people:** the game's own dialogue with a trader, a banker, a stablemaster, a mentor, the
  registrar, an auctioneer, a fisher or a Jobs foreman offers the topic "Services", which opens that person's window.
  See `docs/features/npc-dialogue.md`.
- **Bank:** a banker NPC keeps a character's gold over deaths and restarts. See `docs/features/bank.md`.
- **Auction house:** an auctioneer NPC, the same lots at every one, where players put up what they carry for bids or
  to buy now and collect what they bought, won or are owed. See `docs/features/auction-house.md`.
- **Trade permits:** what a seller carries sets their terms at the auction house: none (3 lots, a 5% cut), the
  Imperial Registrar's freelance permit from Mercantile 50 for 500 gold (10 lots, 3%), void once Mercantile falls
  below the line, or a chartered merchants' guild's (20 lots, 2%), each lot sealed to match. See
  `docs/features/trade-permits.md`.
- **Notebooks:** a notebook bought for gold (`/notebook`, the G wheel) is an item of its own, named by its title, and the
  game's own book screen shows what was written in it. It is written in the game's open book with the reading live beside
  it, lines centred with a tab, the game's painted capitals as `{M}` and the pictures of its books as
  `{picture:name}` (a server may escape them, or hide some pictures). Whoever carries one
  may write in it, so a stolen ledger can be read and forged. See `docs/features/notebooks.md`.
- **Clearing the ground:** once an hour what players dropped is cleared from the ground, after a warning in everyone's
  chat a minute and ten seconds before. The world's own items stay. See `docs/features/ground-clearing.md`.
- **Goodie box:** a small chest an enemy a player kills sometimes carries. Dropped from the inventory it opens: the
  prizes go into the pack, a show by the rarest plays for everyone near and a card lists them. See
  `docs/features/goodie-box.md`.
- **Delve chest:** a chest that drops where a dungeon run's last creature fell, walked through by everyone; each
  character of the run then takes a share of their own from it, once. See `docs/features/delve-chest.md`.
- **Stable:** a stablemaster NPC sells the game's five horses, one a character, called from the G wheel in the open world
  and ridden by its owner alone. See `docs/features/stable.md`.
- **Specializations:** nine, three in each of the warrior's, the mage's and the support's path, cap how far a
  character's skills and attributes grow. Chosen at a mentor of the path or the Imperial Registrar, changed later for
  gold after a cooldown. Shown on the welcome screen, the F10 character tab and the staff's player card, where an
  administrator also sets the specialization, a stat's cap or its value (`/aspec`, `/acap`, `/astat`). See
  `docs/features/specializations.md`.
- **Fishing:** "Fish" on the G wheel, in any water the rod reaches: cast with power, strike, and fight the fish with
  Space and the rod's lean (A, D). The water, the hour, the weather and the bait (G wheel) decide the species, a skill
  to 100 and each character's records grow with the catches, rods wear. Seen by everyone near. See
  `docs/features/fishing.md`.
- **Fisher:** a fisher NPC buys the catch, sells rods, baits and the lure, mends rods and shows the records: the
  server's five longest fish of each species. Raw fish feed through Hunger and Thirst. See `docs/features/fisher.md`.
- **Notice board:** a board the staff stand in the world, H opens its unsigned notices and lets anyone pin one. See
  `docs/features/notice-board.md`.
- **Building:** the staff mark plots of land on a grid of 1.83 m tiles (`/aplot new`) and place, move and remove the
  game's buildings, fences and furniture on them in architect mode (`/abuild`), a page over the game with a drawer of
  pieces dragged into the world under the mouse. A player buys a plot at its sign, builds on it paying each piece in
  planks, stone bricks and iron ore (half back on removal), and may sell it on at a price of their own. See
  `docs/features/building.md`.
- **Spawn:** the staff set it in the outside world (`/aspawn here`, a button in the panel), a new character goes
  there after closing the game's creator.
- **Level zones:** the zone, not the player's level, decides what spawns and how tough it is: game regions in Oblivion
  levels, spawn levels, swaps of weak leveled lists, removal of weak creatures, zone health and damage multipliers, a
  safe guarded road, the sewers dungeon, `/zone` and staff `/azone`. See `docs/features/zones.md`.
- **Feeding:** Feed on the H wheel opens a wheel of the foods the player carries, what the one in front needs most
  first; a pick gives them one through the Hunger and Thirst mod (`mods/HungerAndThirst`), and the feeding is said
  around as an action.
- **Exchange:** an offer from the H wheel, taken up with Y as for a party, gold and items from hand to hand in a
  window, both sides see both offers and confirm. Names come from the catalogue the mode ships and from the custom
  items the mods define (the SDK's `ICustomItems`, `Admin/KnownItems.cs`), so what a player wears and what players made
  in the game (their potions and enchanted items) stay out of it. The auction house takes the same, a custom item kept
  by its key.
- **Dice:** `/roll` rolls d6, d10, d20 and d100 (up to 5 dice) on the server and shows the line to those around. A 3D
  board (Home, `/board`, the G wheel, the F10 menu) throws them with the mouse or the keys and lands each die on the
  server's number, in one of 12 dice sets kept on the character (`/dice`). The H wheel adds an opposed d20 roll. Every
  roll is logged.
- **Gambling:** Dice Poker and Zenithar's Favor between two players at a marked inn table, with server escrow,
  invitations, raises and rerolls, history in F10 and cancellation by staff. See `docs/features/gambling.md`.
- **Lore card:** a character's card (End, `/mylore`, the G wheel, the F10 menu), its fields picked from a lore list or
  written by the player, each Public or Private. Traits are typed once or rolled with 5d20. Shift+End, `/lore` and the
  H wheel read another player's card. Strangers see a character's race instead of the name, over the head, in
  in-character chat and in notices. They see the name after an introduction (a Y/N ask from the H wheel or
  `/introduce`, taken back with `/forget`), or always if the owner makes it public (`/name`).
- **Player menu (F10):** tabs with the game's medallions: character (name, since when, time played, gold), account
  (ReadyM nick, previous visit, sanctions in force, the language choice when the server knows a second one), dice
  (the set, the last rolls), lore (name Public or Private, the card as the public reads it), faction (found one, answer
  an invitation, or the roll and the ranks with their buttons, `/faction` opens this tab), help with the guides and
  the player's commands under headings (`/help` opens this tab) and the mode's keys.
- **In-game administration:** staff roles from the database (moderator, administrator, owner), duty with `/duty`
  (staff actions only on duty, which shows in the name over the head and spares hunger and thirst until it ends), sanctions with a reason and an audit log
  (kick, ban, mute, freeze, warning, lifting them also for offline players), care of a character (healing, health,
  reviving, gold, the game's items and the mods' custom items by name and kind, for oneself and for players), a
  message to a player, teleports (to a player, to the gates of cities and settlements, back, a step through a wall)
  and a flight as a camera nobody sees (`docs/features/staff-movement.md`), the world's time and the area's weather,
  `/akill <metres>`, which kills the creatures and bandits the spawners made around the staff member, and `/adelve`,
  which sets the tier of the delve chest of the staff member's run for testing.
  The `/admin` panel (also from the G and H wheels
  for the staff): players with a card and their lore card (`/alore` clears a field), items, sanctions in force, the
  audit log by pages, the world, the roll log, the factions.
- **Language:** English (`locales/en`) and Polish (`locales/pl`), chosen in the F10 menu, saved on the account. The
  game's item names are in English in both, because the Polish ones are in the remaster's `Game.locres`, readable
  only with Oodle.

## Where to find information

| Topic | Source |
|---|---|
| Architecture, running, tests, deployment | [DEVELOPMENT.md](DEVELOPMENT.md) |
| A feature in detail: its rules, ways in and how it works | [docs/features/](docs/features/), a file a feature |
| The OblivionMP platform and SDK | [.claude/skills/oblivionmp-platform/SKILL.md](.claude/skills/oblivionmp-platform/SKILL.md), the docs at https://docs.ready.mp/oblivion-mp/docs/what-is-oblivion-mp |

Infer behaviour from the code and the tests. A description in the docs does not confirm that a feature works on the
server.

## Working on the repository

The mode in **C#** (`src/`), the pages in **Vue 3 / Vite** (`ui/`), **PostgreSQL / EF Core** with a migrator of its
own. The commands are in `DEVELOPMENT.md`. How an agent writes, checks and hands work back, whatever the task, is in
[docs/agent-conduct.md](docs/agent-conduct.md). Before working in an area, read:

- Code and code review: the coding standard, [CODING-STANDARD.md](CODING-STANDARD.md), with this repo's rules for
  C#, the update thread and what is sent to players. Claude Code loads it on its own in `src/` and `tests/`.
- Tests and verifying a change: [.claude/skills/testing/SKILL.md](.claude/skills/testing/SKILL.md).
- Texts for players and pages: [.claude/skills/game-ui/SKILL.md](.claude/skills/game-ui/SKILL.md).
- Previewing pages without the game and Playwright: [.claude/skills/ui-playwright/SKILL.md](.claude/skills/ui-playwright/SKILL.md).
- Integration with the platform: [.claude/skills/oblivionmp-platform/SKILL.md](.claude/skills/oblivionmp-platform/SKILL.md).
- The game's meshes, effects and sounds, and models of the mode's own (Blender, Unreal, `~mods`):
  [.claude/skills/game-assets/SKILL.md](.claude/skills/game-assets/SKILL.md).

### Mandatory verification of every new interface

1. An E2E test in headless Playwright through a real player's flow, run once at the end of the work on a page. In
   between, Vitest tests are enough. A build, a render test or a unit test alone does not replace E2E.
2. Screenshots of the states that matter at 1366x768, 1920x1080, 1280x1024 and 2560x1080 (`E2E_SIZES=all`), **opened
   and judged by eye**: readability, wrapping, nothing cut off, scrolling, visible focus.
3. Fixes, verification again, and in the summary a list of the scenarios and resolutions checked and of what cannot
   be checked without the game.

Screenshots, traces and reports stay in `ui/test-results/` and `ui/playwright-report/` (in `.gitignore`).

Do not commit or deploy unless the user asks (`commit` in [docs/agent-conduct.md](docs/agent-conduct.md)).
`./pack.ps1` builds the mod and installs it on the local server, `-PackOnly` only builds it.

Files end lines with LF. A script on Windows keeps them so (Python: `read_bytes` and `write_bytes`, not text mode).
Never an em-dash, anywhere (code, texts, docs, commit messages).
