using CyrodiilRP.Common.Goodies;

namespace CyrodiilRP.Server.Goodies;

// A prize given: Id is the catalogue's id or the custom item's key, which the page draws the icon by.
internal sealed record LootPrize(string Id, string Name, int Count, GoodieRarity Rarity);
