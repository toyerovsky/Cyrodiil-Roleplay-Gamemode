# Goodie box

## 1. What it is

A small padlocked chest an enemy sometimes carries when a player kills it. Dropped from the inventory, it opens: the
prizes go straight into the pack, a show by the rarest of them plays for everyone near, and the player gets a card of
what they got. Nothing reaches the ground, so nobody else can open a player's box or take what came out.

## 2. Rules (as the player sees them)

- **Getting one.** An enemy (a person or a creature) a player kills carries a box in its inventory, to be looted from
  the body like the rest of it, once in `goodies.dropChance` kills (0.05 by default). The hit that kills counts, not a
  later one on the body, and the mode's own people never carry one. Anyone may loot it from the body: tying it to the
  killer would only reward sniping the last hit. The staff give boxes like any other item (the panel's items).
- **Opening one.** Drop it from the inventory. The box leaves the pack and its prize goes in: an item and how many,
  rolled from the box's table. Dropping a stack opens every box in it.
- **Only a drop opens it.** Putting a box in a chest, selling it, trading it or giving it in the trade window move it
  as any other item, so boxes can still be passed on. What cannot be done is leave one on the ground.
- **The show.** The rarest prize of an opening sets it, played on the opener for everyone within 30 m:

  | Rarity | What everyone near sees and hears |
  |---|---|
  | Common | a wispy golden wave with sparks |
  | Uncommon | a white-gold burst of flying sparks |
  | Rare | a gold flash into a swirling ring, and the game's quest-completed fanfare |
  | Legendary | a great golden ring and a white-blue beam into the sky for 3 s, the fanfare, and a line to the whole server: "*Name* found something legendary: *item*!", the name as each reader knows the opener |

- **The card.** The opener gets a card of the prizes: their icons, counts and rarities, the rarest first and glowing,
  one line an item and rarity, at the right of the screen for 10 s, then it fades, or as soon as the player moves
  (1.5 s after it came, so one walking as it comes still sees it); a new card replaces it. It is only to
  be read: it takes no mouse or keys and darkens nothing, so the player plays on (`ui/loot`). A card that held the
  input once left the player under the browser's cursor when the game never drew the page.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| A box dropped from the inventory | The drop refused, the boxes taken, a prize for each into the pack | `Goodies/GoodieBoxes.cs` |
| A player's killing hit on an enemy | Maybe a box in the body's inventory | `Goodies/GoodieDrops.cs` |
| What a box or a delve chest gives | Into the pack, the show, the card, the legendary line | `Goodies/LootRewards.cs` |
| The show | The effects and the fanfare, on each client near | `Goodies/LootShows.cs` (client) |
| The card | Shows only, for 10 s, sends nothing; its page opens with the first card or as a delve run starts | `ui/loot`, `Goodies/LootOverlay.cs` (client) |
| `goodies` in `server/config.json` | The box's name, value, weight, drop chance and table, checked at start | `GoodieSettings.cs` |

## 4. How it works

- **The item** is the custom item `cyrodiilrp.goodie_box`, a copy of a basket (`00024D91`, a misc item that can be
  dropped) with the mesh and icon of the Frostcrag DLC's Magetallow Candles Box (`SM_middlechestjewelry`, the icon of
  `02000D44`, a quest item that cannot be dropped) and the name, value and weight of the config.
- **Opening** is a refused drop. A player's game asks the server before it drops anything (`ItemTransferEvent`, cause
  `Drop`) and drops nothing itself; the server takes the item out of the pack and places it. So the mode cancels the
  drop of a box in `Stage.Validate`, takes the boxes dropped out of the pack (which also proves they were there) and
  adds the prizes, in one write. The player's own game changes nothing during a drop, so the write does not race its
  report of the inventory, which is a whole list.
- **The roll** (`GoodieRules`) picks a line of the table by its weight and a count from its min to its max.
  `LootRules.Merge` makes one line an item and rarity, the rarest first; `LootRules.Best` sets the show.
- **The table** names items of the catalogue by id (`Admin/items.json`), custom items as `custom:<key>`, or one of
  the game's leveled item lists as `list:<editor id>` with the `level` it rolls at (1 to 50). A list line gives what
  the list rolls, as the game rolls it (`LootLists`): from its entries at or below the level, only the highest of
  them unless the list counts all levels, then at most 8 below the highest, a nested list at the same level and its
  count times the entry's. The start check refuses a list that may give nothing at its level or can give an item the
  catalogue lacks. The lists are `Goodies/loot-lists.json`, every `LL0Loot*` and `LL1Loot*` list of `Oblivion.esm`
  and what they nest, written by `python tools/generate-loot-lists.py <catalog loot.json.gz> --write` (`--check`
  compares). Without a
  `loot` in the config the mode's own table is used: gold, food, lockpicks, potions, torches, soul gems, wine, repair
  hammers, an iron longsword, leather boots, and up to 1,000 gold as the legendary prize.
- **The show** is the RPC `LootShow` (the point and the rarity by name) to every player `Proximity.FindAround` finds,
  each client playing it with `IVisualEffects` and `ISounds`: `NS_Spell_Restore_AreaEffect_Small`,
  `NS_Spell_Restore_Casting_OnTarget`, `NS_Spell_Reflect_AreaEffect_Medium`, `NS_Spell_Reflect_AreaEffect_Giant` with
  `NS_SE13JygaFX01_Forward` (it loops, so it is stopped after 3 s), and `ui_quest_completed`. The card is the RPC
  `LootCard`, a `LootCardView` as JSON.
- **The box in the body** is written into the slain enemy's inventory a second after the kill (`GoodieDrops.PutInAfter`):
  the client that runs the enemy reports its inventory as a whole list, and at death the game drops the enemy's weapon
  out of it, so a box written before that list arrives would be lost under it. A kill counts once the enemy is known
  dead (`Vitals.IsDead`, as the zones read it), and every enemy a player kills is logged with its roll.
- **No animation of ground items.** A client places a ground item once, where it is when it first arrives, and its own
  physics moves it from then on: a box the server moved up step by step showed at the top at once and fell. Raising or
  throwing an item needs the client to do it, which the SDK does not offer yet.

## Not confirmed in game

The show (the effects' size and height, the beam's length, the fanfare heard), the card over the game, the legendary
line, and that a refused drop leaves the game's inventory as it was.
