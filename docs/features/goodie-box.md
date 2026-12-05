# Goodie box

## 1. What it is

A small padlocked chest an enemy sometimes carries when a player kills it. Looted from the body, then dropped and
picked up again, it opens: what was inside appears in the air above where it lay and falls to the ground. A proof of
the idea, after the "goodie box" of a server of another game.

## 2. Rules (as the player sees them)

- **Getting one.** An enemy (a person or a creature) a player kills carries a box in its inventory, to be looted from
  the body, once in `goodies.dropChance` kills (0.05 by default). The hit that kills counts, not a later one on the
  body, and the mode's own people never carry one. The staff give boxes like any other item (the panel's items, the
  custom items).
- **Opening one.** Drop it and pick it up. The pickup never reaches the pack: the box bursts into its prize, an item
  and how many, rolled from the box's table, which appears a little above where it lay and falls to the ground. A
  stack picked up bursts into as many prizes as boxes were picked up, a little apart.
- The box is a misc item: it cannot be eaten or used in alchemy.

## 3. Ways in

| Way in | What it does | Code |
|---|---|---|
| A box picked up from the ground | The pickup refused, the boxes taken off the ground, a prize for each | `Goodies/GoodieBoxes.cs` |
| A player's killing hit on an enemy | Maybe a box in the body's inventory | `Goodies/GoodieDrops.cs` |
| `goodies` in `server/config.json` | The box's name, value, weight, drop chance and table, checked at start | `GoodieSettings.cs` |

## 4. How it works

- **The item** is the custom item `cyrodiilrp.goodie_box`, a copy of a basket (`00024D91`, a misc item that can be
  dropped) with the mesh and icon of the Frostcrag DLC's Magetallow Candles Box (`SM_middlechestjewelry`, the icon of
  `02000D44`, a quest item that cannot be dropped) and the name, value and weight of the config.
- **Opening** is a refused pickup. A player's game asks the server before it takes anything from the world
  (`ItemTransferEvent`, cause `Pickup`), so the mode cancels the pickup of a box in `Stage.Validate`, takes as many
  boxes as the request names off the ground and makes a prize for each: a ground item the server makes (`DroppedItem`,
  a ref id from `ServerRefIds`, owned by the cell's master so its game lets it fall) 60 units above the box, up to 30
  to either side. The player must be in the box's area.
- **No rise first.** A client places a ground item once, where it is when it first arrives, and its own physics moves
  it from then on: a box of the server's own moved up step by step showed at the top at once and fell. Raising or
  throwing an item needs the client to do it, which the SDK does not offer yet.
- **The roll** (`GoodieRules`) picks a line of the table by its weight and a count from its min to its max.
- **The table** names items of the catalogue by id (`Admin/items.json`) or custom items as `custom:<key>`. Without a
  `loot` in the config the mode's own table is used: gold, food, lockpicks, potions, torches, soul gems, wine, repair
  hammers, an iron longsword, leather boots, and up to 1,000 gold as the legendary prize.
- **The box in the body** is written into the slain enemy's inventory a second after the kill (`GoodieDrops.PutInAfter`):
  the client that runs the enemy reports its inventory as a whole list, and at death the game drops the enemy's weapon
  out of it, so a box written before that list arrives would be lost under it. A kill counts once the enemy is known
  dead (`Vitals.IsDead`, as the zones read it), and every enemy a player kills is logged with its roll.
- Prizes are ground items like any other, so the hourly clearing of the ground takes the ones nobody picks up
  (`docs/features/ground-clearing.md`).
