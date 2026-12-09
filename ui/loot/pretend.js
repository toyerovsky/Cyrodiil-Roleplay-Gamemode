const ANSWER_MS = 50;

const prize = (id, name, count, rarity) => ({ id, name, count, rarity });

// #delve: a delve chest's share. #many: a stack of boxes dropped at once, a legendary among them. #custom: a custom item,
// which has no icon of the traders' atlas.
const CARDS = {
  "": { source: "GoodieBox", prizes: [prize("Lockpick", "Lockpick", 6, "Common")] },
  delve: {
    source: "DelveChest",
    prizes: [
      prize("WeapIronLongsword", "Iron Longsword", 1, "Rare"),
      prize("SoulGemEmpty3Common", "Common Soul Gem", 1, "Uncommon"),
      prize("PotionRestoreHealthW", "Weak Potion of Healing", 2, "Common"),
      prize("Gold001", "Gold", 34, "Common"),
    ],
  },
  many: {
    source: "GoodieBox",
    prizes: [
      prize("Gold001", "Gold", 900, "Legendary"),
      prize("LeatherBoots", "Leather Boots", 1, "Rare"),
      prize("SoulGemEmpty1Petty", "Petty Soul Gem", 3, "Uncommon"),
      prize("DrinkWine1SurilieGood", "Surilie Brothers Wine", 2, "Uncommon"),
      prize("Lockpick", "Lockpick", 17, "Common"),
      prize("PotionRestoreHealthW", "Weak Potion of Healing", 5, "Common"),
      prize("Sweetroll", "Sweetroll", 3, "Common"),
      prize("Torch02", "Torch", 2, "Common"),
    ],
  },
  custom: { source: "GoodieBox", prizes: [prize("hunger.water", "Water", 2, "Uncommon")] },
};

export function pretendGame(readym) {
  const card = CARDS[location.hash.slice(1)] ?? CARDS[""];
  readym.onSend((message) => {
    if (message === "LootReady") setTimeout(() => readym.emit("State", JSON.stringify(card)), ANSWER_MS);
    if (message === "LootClose") setTimeout(() => readym.emit("Closed"), 0);
  });
}
