namespace CyrodiilRP.Server.Goodies;

// What the player's card lists: where the prizes came from and the prizes, the rarest first.
internal sealed record LootCardView(LootSource Source, IReadOnlyList<LootPrize> Prizes);
