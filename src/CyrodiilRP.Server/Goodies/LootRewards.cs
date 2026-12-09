using System.Globalization;
using System.Numerics;
using System.Text.Json;
using CyrodiilRP.Common.Chat;
using CyrodiilRP.Common.Goodies;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Chat;
using CyrodiilRP.Server.Localization;
using CyrodiilRP.Server.Network;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server.Goodies;

// Gives a player what a goodie box or a delve chest rolled: into their pack at once, with a show by the rarest prize
// for everyone near, a card of the prizes for the player, and a line to the whole server for a legendary one.
[Service]
internal sealed partial class LootRewards(
    ICustomItems customItems,
    KnownItems knownItems,
    Inventories inventories,
    Proximity proximity,
    RpcHandlers rpc,
    RpChat chat,
    ILogger logger)
{
    // Game units, about centimetres: far enough to see the show from across a room or a camp.
    private const float ShowRange = 3000f;

    public void Give(OnlinePlayer player, MainCharacter main, IReadOnlyList<GoodieCard> won, LootSource source)
    {
        var pack = main.As<Equipment>();
        var given = new List<LootPrize>();
        foreach (var card in won)
        {
            if (!TryResolve(card.Loot.Item, out var item))
            {
                logger.LogError("[CyrodiilRP] A {Source} rolled {Item}, which is no item now, so {Player} got nothing for it.", source, card.Loot.Item, player.Ref);
                continue;
            }

            inventories.Add(pack, new InventoryEntry(item, card.Count, 0));
            given.Add(new LootPrize(IconIdOf(card.Loot.Item), knownItems.Describe(item)?.Name ?? card.Loot.Item, card.Count, card.Loot.Rarity));
        }

        if (given.Count == 0)
            return;

        var prizes = LootRules.Merge(given);
        var best = LootRules.Best(prizes);
        ShowAt(proximity.FindAround(player.Id, ShowRange), main.Position, best);
        rpc.SendLootCard(player.Id, JsonSerializer.Serialize(new LootCardView(source, prizes), LootJson.Default.LootCardView));
        if (best == GoodieRarity.Legendary)
            chat.Broadcast(ChatLineKind.Announcement, GoodiesText.Legendary(new ShownName(player), prizes[0].Name));

        logger.LogInformation("[CyrodiilRP] {Player} got from a {Source}: {Prizes}.", player.Ref, source,
            string.Join(", ", prizes.Select(prize => string.Create(CultureInfo.InvariantCulture, $"{prize.Count} x {prize.Name} ({prize.Rarity})"))));
    }

    public void ShowAt(IEnumerable<PlayerId> to, Vector3 spot, GoodieRarity rarity)
    {
        var name = rarity.ToString();
        foreach (var player in to)
            rpc.SendLootShow(player, spot.X, spot.Y, spot.Z, name);
    }

    public bool TryResolve(string id, out NetworkFormId item)
    {
        if (id.StartsWith(KnownItems.CustomPrefix, StringComparison.Ordinal))
            return customItems.TryGet(id[KnownItems.CustomPrefix.Length..], out item);

        if (ItemCatalog.Shipped.All.FirstOrDefault(known => known.Id.Equals(id, StringComparison.Ordinal)) is { } game)
        {
            item = new FormId(game.Form);
            return true;
        }

        item = default;
        return false;
    }

    private static string IconIdOf(string id) =>
        id.StartsWith(KnownItems.CustomPrefix, StringComparison.Ordinal) ? id[KnownItems.CustomPrefix.Length..] : id;
}
