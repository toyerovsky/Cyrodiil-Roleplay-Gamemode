# Trade permits

## 1. What it is

A merchant's standing at the auction house. A trade permit is an item the character carries, and the best one carried
as a lot is put up sets how many lots they keep open and how much of a sale the house keeps. There are three ways to
sell: with no permit, with the Imperial office's freelance permit, or with a chartered merchant guild's permit.

## 2. Rules (as the player sees them)

| Seller | How it is had | Open lots | The house's cut | Seal on a lot |
|---|---|---|---|---|
| No permit | Everyone | 3 | 5% | None |
| Freelance | Bought from the Imperial Registrar from Mercantile 50, for 500 gold | 10 | 3% | White wax, a double gold line |
| Merchant guild | Given by a chartered merchants' guild's rank that holds `Permits` | 20 | 2% | Wax in the guild city's colour, the game's flourish |

- **The freelance permit** ("Imperial Trade Permit") is bought on the registrar's Trade permit tab: the reader's
  Mercantile against the line, the price, the terms with and without it, and the warning that the permit is void upon
  forgetting your craft. A character carries one at most.
- **The Imperial office's check:** a minute after the last, and as a character enters the world, every freelance permit
  of a character whose Mercantile is below the line is taken, with a notice in the corner. Nothing is refunded.
- **A guild's permit** ("<faction> Trade Permit") is given by a member of a rank that holds `Permits` (a leader always
  may), to a member in the world who does not carry one, from the F10 Faction tab's Give permit or
  `/faction permit <member>`. It stays with the holder after they leave the guild: the guild takes it back by hand, as
  any item. When the staff take the charter back, every permit of the guild is void (it stays an item, with no terms).
- **A permit is an item:** it can be given, traded, dropped or stolen, so a forged or passed permit works for whoever
  carries it. It is never put up at the auction house and is worth nothing to a trader.
- **A guild of a city:** the staff charter a merchants' guild (a faction of that kind, see
  `docs/features/factions.md`) with `/afaction charter <faction> <city|none>` or the panel's Factions tab. The cities: the Imperial City, Anvil, Bravil, Bruma, Cheydinhal, Chorrol, Leyawiin, Skingrad. The city
  sets the seal's colour and shows on the faction's card.
- A lot keeps the terms it was put up at until it closes: a seller who loses a permit keeps the old cut on lots already
  up, and the lot cap applies to the next one put up.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| The registrar's window, Trade permit tab | Buys the freelance permit | `ui/mentor`, `Specializations/Mentors.OnPermitBought` |
| `/faction permit <member>`, F10 Faction tab | A guild's rank gives its permit | `Faction/FactionCommands.GivePermit` |
| `/afaction charter <faction> <city\|none>`, `/admin` Factions tab | Staff: charters a guild or takes the charter back | `Faction/FactionStaffCommands.GiveCharter` |
| The auction house's Sell tab | Shows the reader's permit and terms | `ui/auction/SellTab.vue` |

## 4. How it works

- **The permits** are custom items (`ICustomItems`, copies of the Mages Guild's charter with no value) defined by
  `Permits/MerchantPermits.cs`: the key `cyrodiilrp.permit.freelance`, and `cyrodiilrp.permit.guild.<faction id>` for
  each chartered faction, defined at start and as a faction is chartered. A renamed guild's permit keeps its old name
  until the next start.
- **What a permit reads** (`Permits/PermitBooks.cs`): its terms through the SDK's `IBookTexts`, ending with its wax
  seal, the auction page's seal in the same colour: the Imperial office's white, a guild's in its city's. The seals are
  PNGs (`Permits/Seals`, baked by `ui/scripts/bake-book-seals.py` from `ui/rp/art/seal.webp` with RpSeal's filters),
  shipped as `server/seals` and registered as book pictures through the SDK's `IBookPictures` by `PermitSeals`, which
  sends them to every player.
- **Reading a seller** (`MerchantPermits.Read`): the inventory's custom items, a guild permit of a faction still
  chartered first, then the freelance one, else none. `AuctionSettings.FindTerms` turns it into the cut and the lot cap.
- **Database:** `factions.merchant_city` (`None` or a city), and on `auction_lots` the seller's `seller_tier`,
  `seller_city` and `cut_percent` as the lot was put up (migration `MerchantPermits`, existing lots and factions at no
  permit and the old 5%). A constraint keeps the city on guild lots alone and the cut at most half.
- **Config:** `permits` (`freelanceMercantile`, `freelancePrice`, `checkSeconds`) and the tiers of `auction`, see
  `DEVELOPMENT.md`.
- **Audit:** `economy.permit_buy`, `faction.permit` and the staff's `faction.charter`.

## 5. Not built yet

- A guild's seal tinted by a colour of its own choosing rather than its city's.
- A way for a guild to take a permit back other than by hand.
- Not checked in the game: the permit item's look and name in the inventory, the check taking it, and the seals on the
  auction house's lots.
