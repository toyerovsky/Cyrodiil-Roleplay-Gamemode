# Cyrodiil RP: development

A roleplay gamemode for OblivionMP: a mod with a server half (`src/CyrodiilRP.Server`) and a client half
(`src/CyrodiilRP.Client`) on the SDK, PostgreSQL through EF Core (`src/CyrodiilRP.Data`) with its own
migrator (`src/CyrodiilRP.Migrator`), Vue pages (`ui/`) and texts in `locales/`.

The SDK comes with the repository, not from nuget.org: the server half feeds players through the Hunger and Thirst mod
(`src/Roleplay.HungerAndThirst.*`, `ISustenance`), which needs the statuses of oblivion-mod's `rp-framework` branch, and
that branch's SDK is released nowhere. Its NuGet packages are in `.sdk/`, the source `nuget.config` names, and
`Directory.Build.props` reads the version from them, so a clone builds and runs its tests with no server and no
oblivion-mod checkout. They are kept in Git LFS: run `git lfs install` once before cloning, or `git lfs pull` in a clone
made without it. A checkout from before the packages were tracked still holds the ones `pack.ps1` copied there: delete
them with `git clean -f .sdk`. The mode's own models are in Git LFS too: `mod/paks` holds the container cooked from
`design/models` with Unreal (`design/README.md`), since the server that builds the mod cannot run Unreal, and
`pack.ps1` puts it into the mod's `client/paks`, which the launcher hands to every player's game.

A server package from *rp-framework CI* carries the SDK it was built with in `sdk/`, and `pack.ps1` refuses a server
built with another one than `.sdk/` holds, so the mods are deployed to what they were compiled against. To move to a
newer SDK, unpack its server, run `./pack.ps1 -TakeSdk -PackOnly` and commit `.sdk/` with the code that needs it. The
server needs `Roleplay.HungerAndThirst` installed (a manifest dependency) and the `rp-framework` build of the game's
OblivionMp mod.

`src/CyrodiilRP.Common` goes to every player with the client, so it holds only what both halves read: the RPC contract
(`RpContracts`), the chat's line and limits (`ChatLine`, `ChatLineKind`, `ChatLimits`), the mark of the mode's
traders, bankers and stablemasters (`TraderOrigin`), the ids of the mode's topic in the game's dialogue (`TalkTopic`),
who stands in front of whom (`FrontCone`) and the staff's mark in a nickname (`Nameplate`). What a page shows (the `*View` records) and its JSON context (`*Json`) are the server's, in the
folder of the service that builds them: the client hands the JSON to the page as it comes and never reads it.

## Setup

Requirements: .NET SDK 10 (`global.json`), Node.js 22+, Docker, and the OblivionMP server unpacked in this folder as
`oblivion-server-*/` (the newest is used, or the one `OBLIVIONMP_SERVER` names).

```powershell
docker compose -f infra/docker-compose.yml up -d --wait   # PostgreSQL on localhost:5433
dotnet tool restore
dotnet run --project src/CyrodiilRP.Migrator              # or: CyrodiilRP.Migrator "<connection string>"
cd ui; npm ci; npx playwright install chromium
```

## Build and deploy

```powershell
./pack.ps1                 # build, database up, migrations, the mods into the server's mods/ (their config.json kept)
./pack.ps1 -Test           # the tests first, and the packed mod on the real server before it is installed
./pack.ps1 -SkipDatabase   # leave the database alone
./pack.ps1 -PackOnly       # only build the mods into out/mods
```

`pack.ps1` needs PowerShell 7, on Linux `pwsh`. It packs for a Windows or a Linux server from either OS. It builds
`CyrodiilRP`, `Roleplay.HungerAndThirst`, `Roleplay.Jobs` and `Roleplay.Emotes`, refuses while that server runs and keeps each deployed
`server/config.json`: a new mod is put together in `<server>/mods-staging`, the deployed config copied into it as it is (an empty one too), and the
folders are swapped. Until the swap the deployed mod stays as it was. A deploy that stops half way leaves the mod
deployed before, config and all, in `mods-staging/<mod>.previous`, and the next one refuses until it is gone.
The server refuses a config without a connection string and a database at another migration than its own build
(`Run CyrodiilRP.Migrator` in its log). After a model change:
`dotnet ef migrations add <Name> --project src/CyrodiilRP.Data --output-dir Migrations`.

`mods/CyrodiilRP/server/config.json`:

| Key | What |
|---|---|
| `database.connectionString` | the PostgreSQL the migrator prepared |
| `owners` | ReadyM account ids (the admin panel's Players view) holding every permission |
| `startingGold` | gold a new character is owed once, in the same write that makes the character, delivered after the starting kit |
| `chat` | ranges of say, shout, whisper and emotes, in game units (about centimetres) |
| `away` | `afterMinutes` (5): how long a player stands still, does not turn, does not write and touches no window before their name shows `[AFK]`; the screen asks 30 s before (`docs/features/away.md`) |
| `zones` | `enabled`, ordered `entries` (names, level modes, cell polygons, world spaces, interiors, strength, spawns), list swaps, removals, hand-placed creature strength and road guards. Tune in the deployed config and restart without a build. See `docs/features/zones.md`. |
| `economy` | `maxPayment`: the most gold one trade or `/agold` moves |
| `factions` | `foundingFee`: the gold a founder pays from what they carry (500 by default, 0 founds for free) |
| `stable` | the gold each horse costs at a stablemaster: `paint`, `bay`, `chestnut`, `white`, `black` (500, 1000, 2500, 4000 and 5000 by default, as the game's stables ask; 0 gives it away, below 0 stops the mod) |
| `specializations` | `firstPrice` (0) and `changePrice` (1000) in gold, `changeCooldownSeconds` (left out: 30 in a Debug build, 60 in a Release one; a live server sets its own, 259200 is three days), the caps `trainedSkillCap` (60), `limitedSkillCap` (30), `trainedAttributeCap` (75), `limitedAttributeCap` (50) and `unchosenSkillCap` (50), and `potions` (`PlayerMade`, `All` or `Off`): see `docs/features/specializations.md` |
| `noticeBoards` | the notice boards: `shown` (10), `minLength` and `maxLength` (1 and 300), `perCharacter` (3), `cooldownMinutes` (5), `expiryDays` (7) and `asset`, the game's form a board stands as (`docs/features/notice-board.md`) |
| `auction` | the auction house: `listingFeePercent` (2), `cutPercent` (5) and `maxLots` (3) for a seller with no trade permit, `freelance` (`cutPercent` 3, `maxLots` 10) and `guild` (`cutPercent` 2, `maxLots` 20) for one with a permit, `durationHours` (12, 24, 48), `bidStepPercent` (5) and `extendMinutes` (5) (`docs/features/auction-house.md`) |
| `building` | `mostTiles` (64), the longest side of a plot in tiles; `plotHeight` (1500 cm), `plotPrice` (5000) and `plotWeeklyTax` (100), what a new plot starts with; `signAsset`, the game's form a plot's sign stands as; `pieces`, the architect's drawer, which replaces the shipped catalogue whole (`docs/features/building.md`) |
| `permits` | the trade permits: `freelanceMercantile` (50) and `freelancePrice` (500) for the registrar's freelance permit, and `checkSeconds` (60) between the Imperial office's checks (`docs/features/trade-permits.md`) |
| `notebooks` | the notebooks: `price` (10) in gold for a new one, `maxTitleLength` (40), `maxLength` (4000) letters and `maxLines` (200), which together must fit a book, `ornaments` (`Allowed`): `Escaped` writes `{M}` and `{picture:name}` as typed instead of the game's painted capital and picture, `hiddenPictures` (none): pictures players may not use, kept for the server's documents, and `maxScratches` (40): the most letters one writing scratches off a written notebook (`docs/features/notebooks.md`) |
| `lore` | the lore card: `catalogMode` (`Canon` by default) and `allowImplausibleSubtypes` (`false`: no kinds that do not fit the race's body, such as the Senche) |

## Pages' pictures

The pages draw with the game's own UI textures: the menu paper, the merchant's wooden board and brass clip, a lowered
and a raised paper tab cut from the game's tab strips, its buttons and filter chips, the list's highlight,
the ornament under a title, the HUD's dark box and the boss bar's diamond tab. `ui/scripts/bake-game-art.py` cuts,
colours and sizes them from a retoc export of the game's paks into `ui/rp/art/game` (and the notification's pieces into
the Jobs panel's `art/`), which are committed. Run it again only to change a cut or a colour (Python with Pillow and
NumPy):

```powershell
python -I ui/scripts/bake-game-art.py "<export>/Art/UI"
```
