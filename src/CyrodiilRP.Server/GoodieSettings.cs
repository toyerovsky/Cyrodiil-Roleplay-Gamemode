using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Goodies;

namespace CyrodiilRP.Server;

// The goodie box: what the item is called and worth, how often a killed enemy drops one, and what it holds.
internal sealed class GoodieSettings
{
    public string Name { get; set; } = "Goodie Box";

    public int Value { get; set; } = 25;

    public float Weight { get; set; } = 1f;

    // Of every enemy a player kills, 0 to 1.
    public double DropChance { get; set; } = 0.05;

    public List<GoodieLoot> Loot { get; set; } =
    [
        new() { Item = "Gold001", Min = 10, Max = 40, Weight = 30, Rarity = GoodieRarity.Common },
        new() { Item = "Sweetroll", Min = 2, Max = 4, Weight = 25, Rarity = GoodieRarity.Common },
        new() { Item = "Lockpick", Min = 3, Max = 8, Weight = 25, Rarity = GoodieRarity.Common },
        new() { Item = "PotionRestoreHealthW", Min = 1, Max = 3, Weight = 25, Rarity = GoodieRarity.Common },
        new() { Item = "Torch02", Min = 1, Max = 2, Weight = 15, Rarity = GoodieRarity.Common },
        new() { Item = "Gold001", Min = 50, Max = 120, Weight = 10, Rarity = GoodieRarity.Uncommon },
        new() { Item = "SoulGemEmpty1Petty", Min = 1, Max = 2, Weight = 12, Rarity = GoodieRarity.Uncommon },
        new() { Item = "DrinkWine1SurilieGood", Min = 1, Max = 2, Weight = 12, Rarity = GoodieRarity.Uncommon },
        new() { Item = "RepairHammer", Min = 2, Max = 4, Weight = 12, Rarity = GoodieRarity.Uncommon },
        new() { Item = "WeapIronLongsword", Min = 1, Max = 1, Weight = 5, Rarity = GoodieRarity.Rare },
        new() { Item = "LeatherBoots", Min = 1, Max = 1, Weight = 5, Rarity = GoodieRarity.Rare },
        new() { Item = "SoulGemEmpty2Lesser", Min = 1, Max = 1, Weight = 5, Rarity = GoodieRarity.Rare },
        new() { Item = "Gold001", Min = 200, Max = 400, Weight = 4, Rarity = GoodieRarity.Rare },
        new() { Item = "Gold001", Min = 750, Max = 1000, Weight = 1, Rarity = GoodieRarity.Legendary },
    ];

    // A wrong value stops the mod at start.
    public void RequireValid(ItemCatalog catalog)
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new InvalidOperationException("server/config.json: goodies.name is empty.");

        if (DropChance is < 0 or > 1)
            throw new InvalidOperationException($"server/config.json: goodies.dropChance is {DropChance}, not between 0 and 1.");

        if (Loot.Count == 0)
            throw new InvalidOperationException("server/config.json: goodies.loot is empty, so a box would hold nothing.");

        foreach (var loot in Loot)
        {
            if (!loot.Item.StartsWith(KnownItems.CustomPrefix, StringComparison.Ordinal)
                && !catalog.All.Any(item => item.Id.Equals(loot.Item, StringComparison.Ordinal)))
                throw new InvalidOperationException($"server/config.json: goodies.loot names {loot.Item}, which the item catalogue does not have.");

            if (loot.Weight < 1)
                throw new InvalidOperationException($"server/config.json: goodies.loot {loot.Item} has weight {loot.Weight}, below 1.");

            if (loot.Min < 1)
                throw new InvalidOperationException($"server/config.json: goodies.loot {loot.Item} has min {loot.Min}, below 1.");

            if (loot.Max < loot.Min)
                throw new InvalidOperationException($"server/config.json: goodies.loot {loot.Item} has max {loot.Max}, below its min {loot.Min}.");
        }
    }
}
