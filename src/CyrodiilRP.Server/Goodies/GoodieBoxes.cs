using System.Numerics;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Items;
using OblivionMP.SDK.Serverside.World;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Goodies;

// The goodie box: a misc item that opens when a player picks it up from the ground. The player's game asks the server
// before it takes anything from the world, so the server refuses the pickup, takes the boxes picked up off the ground
// and bursts each into a prize rolled from the table, which appears a little above where it lay and falls. A client
// places a ground item once, where it is when it first arrives, and its own physics moves it from then on: the
// server cannot raise the box first.
[Service]
internal sealed partial class GoodieBoxes(
    ICustomItems customItems,
    KnownItems knownItems,
    IEntities entities,
    WorldRefs refs,
    ServerRefIds refIds,
    OnlinePlayers online,
    RpConfig config,
    ILogger logger)
{
    public const string Key = "cyrodiilrp.goodie_box";

    // A basket, a misc item that can be dropped, unlike the Frostcrag DLC's Magetallow Candles Box, a quest item whose
    // small padlocked chest and icon the box is shown with.
    private static readonly FormId Box = new(0x00024D91);

    private static readonly FormId CandlesBox = new(0x02000D44);

    private const string ChestMesh = "/Game/Art/Environment/furniture/middleclass/SM_middlechestjewelry.SM_middlechestjewelry";

    // Game units, about centimetres: the prizes appear this far above the box and this far apart at most.
    private static readonly Vector3 PopUp = new(0f, 0f, 60f);

    private const float Scatter = 30f;

    public bool TryFind(out NetworkFormId box) => customItems.TryGet(Key, out box);

    private void Start()
    {
        var settings = config.Goodies;
        customItems.Define(Key, CustomItem.CopyOf(Box)
            .WithIconOf(CandlesBox)
            .WithMesh(ChestMesh)
            .WithName(settings.Name)
            .WithValue(settings.Value)
            .WithWeight(settings.Weight));
    }

    [EventHandler(Stage.Validate)]
    public void OpenOnPickup(in ItemTransferEvent transfer, EventContext context)
    {
        if (transfer.Cause != ItemTransferCause.Pickup || transfer.From.Kind != ItemHolderKind.World || !TryFind(out var box)
            || !TryFindOnGround(transfer.From.RefId, box, out var item))
            return;

        context.Cancel();
        if (!online.TryGet(context.Origin, out var player) || !player.IsPlaying || !IsNear(context.Origin, item))
        {
            logger.LogWarning("[CyrodiilRP] {Player} reached for goodie box {RefId:X8} from where they cannot, refused.", context.Origin, item.RefId);
            return;
        }

        if (!entities.TryGetScope(EntityHandle.Of(item), out Cell cell))
        {
            logger.LogError("[CyrodiilRP] Goodie box {RefId:X8} lies in no cell, so it was not opened.", item.RefId);
            return;
        }

        var count = Math.Clamp(transfer.Stack.Count, 1, item.StackSize);
        var spot = item.Position;
        if (count >= item.StackSize)
            entities.Delete(item);
        else
            item.StackSize -= count;

        for (var opened = 0; opened < count; opened++)
            Burst(player.Ref, cell, spot + PopUp);
    }

    private void Burst(string player, Cell cell, Vector3 spot)
    {
        var won = GoodieRules.Roll(config.Goodies.Loot, Random.Shared.NextDouble);
        if (!TryResolve(won.Loot.Item, out var prize))
        {
            logger.LogError("[CyrodiilRP] The goodie box rolled {Item}, which is no item now, so {Player} got nothing.", won.Loot.Item, player);
            return;
        }

        var item = entities.Create<DroppedItem>(cell, cell.MasterClient);
        item.RefId = refIds.Next();
        item.BaseId = prize;
        item.StackSize = won.Count;
        item.Durability = InventoryEntry.NoInstanceOverride;
        item.Charge = InventoryEntry.NoInstanceOverride;
        item.Position = spot + new Vector3(Spread(), Spread(), 0f);
        var name = knownItems.Describe(prize)?.Name ?? won.Loot.Item;
        logger.LogInformation("[CyrodiilRP] {Player} opened a goodie box: {Count} x {Item} ({Rarity}).", player, won.Count, name, won.Loot.Rarity);
    }

    private static float Spread() => (Random.Shared.NextSingle() * 2f - 1f) * Scatter;

    // A box on the ground was dropped there, so its ref id is one the server handed out, the same in no other dimension.
    private bool TryFindOnGround(uint refId, NetworkFormId box, out DroppedItem found)
    {
        foreach (var item in entities.Query<DroppedItem>())
        {
            if (item.RefId == refId && item.BaseId == box)
            {
                found = item.Keep();
                return true;
            }
        }

        found = default;
        return false;
    }

    private bool IsNear(PlayerId player, DroppedItem item) =>
        entities.TryLookup(player, out MainCharacter main) && entities.TryGetScope(main, out Area area)
        && refs.IsInArea(EntityHandle.Of(item), area.FullAreaId.Area);

    private bool TryResolve(string id, out NetworkFormId item)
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
}
