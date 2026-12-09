using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Common.Items;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Goodies;

// The goodie box: a misc item that opens when its owner drops it. A player's game asks the server before it drops
// anything, and the server takes the item out of the pack and places it, so the drop of a box is refused: the boxes
// leave the pack and their prizes go into it in the same write, and nothing reaches the ground for anyone else.
[Service]
internal sealed partial class GoodieBoxes(
    ICustomItems customItems,
    IEntities entities,
    Inventories inventories,
    LootRewards rewards,
    OnlinePlayers online,
    RpConfig config,
    ILogger logger)
{
    public const string Key = "cyrodiilrp.goodie_box";

    // A basket, a misc item that can be dropped, unlike the Frostcrag DLC's Magetallow Candles Box, a quest item whose
    // small padlocked chest and icon the box is shown with.
    public static readonly FormId Basket = new(0x00024D91);

    public static readonly FormId CandlesBox = new(0x02000D44);

    public const string ChestMesh = "/Game/Art/Environment/furniture/middleclass/SM_middlechestjewelry.SM_middlechestjewelry";

    public bool TryFind(out NetworkFormId box) => customItems.TryGet(Key, out box);

    private void Start()
    {
        var settings = config.Goodies;
        customItems.Define(Key, CustomItem.CopyOf(Basket)
            .WithIconOf(CandlesBox)
            .WithMesh(ChestMesh)
            .WithName(settings.Name)
            .WithValue(settings.Value)
            .WithWeight(settings.Weight));
    }

    [EventHandler(Stage.Validate)]
    public void OpenOnDrop(in ItemTransferEvent transfer, EventContext context)
    {
        if (transfer.Cause != ItemTransferCause.Drop || transfer.From.Kind != ItemHolderKind.Player || !TryFind(out var box)
            || transfer.Stack.BaseId != box)
            return;

        context.Cancel();
        if (!online.TryGet(context.Origin, out var player) || !player.IsPlaying || !entities.TryLookup(context.Origin, out MainCharacter main))
        {
            logger.LogWarning("[CyrodiilRP] {Player} dropped a goodie box while not in the game, refused.", context.Origin);
            return;
        }

        if (transfer.Stack.Count < 1 || !inventories.TryTake(main.As<Equipment>(), transfer.Stack))
        {
            logger.LogWarning("[CyrodiilRP] {Player} dropped {Count} goodie boxes they do not carry, refused.", player.Ref, transfer.Stack.Count);
            return;
        }

        var won = Enumerable.Range(0, transfer.Stack.Count)
            .Select(_ => GoodieRules.Roll(config.Goodies.Loot, Random.Shared.NextDouble, LootLists.Shipped))
            .ToList();
        rewards.Give(player, main, won, LootSource.GoodieBox);
    }
}
