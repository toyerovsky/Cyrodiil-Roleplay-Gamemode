using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Building;

// The building materials in a character's pack: what a piece costs, whether the builder carries it, and taking and giving
// it. Every item of a material counts as it, so a pack of mixed stone bricks pays for stone. Update thread only.
[Service]
internal sealed partial class BuildingMaterials(Plots plots, ICustomItems customItems, IEntities entities, Inventories inventories, ILogger logger)
{
    // The staff on duty build without paying.
    public static bool Pays(OnlinePlayer player) => player.DutySince is null;

    public IReadOnlyList<MaterialSettings> Materials => plots.Settings.Materials;

    public MaterialBill CostOf(Piece piece) => PieceCosts.CostOf(piece, PieceCosts.SizeOf(piece, plots.Catalog), plots.Settings.CostRules);

    public string NameOf(string material) =>
        Materials.FirstOrDefault(each => each.Key == material)?.Name ?? throw new InvalidOperationException($"No building material is '{material}'.");

    // What the pack holds of every material, in the order of the settings.
    public MaterialBill Held(OnlinePlayer player) =>
        MaterialBill.Of(Materials.Select(material => new MaterialAmount(material.Key, Count(player, material))));

    // What the pack lacks of the bill: empty when it carries all of it.
    public MaterialBill Missing(OnlinePlayer player, MaterialBill bill)
    {
        var held = Held(player);
        return MaterialBill.Of(bill.Amounts.Select(amount => amount with { Count = amount.Count - held.CountOf(amount.Material) }));
    }

    // All of it or none: false, with nothing taken, when the pack lacks any.
    public bool TryTake(OnlinePlayer player, MaterialBill bill)
    {
        if (bill.IsEmpty)
            return true;

        if (!TryFindPack(player, out var pack) || !Missing(player, bill).IsEmpty)
            return false;

        foreach (var amount in bill.Amounts)
        {
            var left = amount.Count;
            foreach (var item in ItemsOf(MaterialOf(amount.Material)))
            {
                var taking = Math.Min(left, inventories.CountCarried(pack, Stack(item, 1)));
                if (taking > 0 && !inventories.TryTake(pack, Stack(item, taking)))
                    throw new InvalidOperationException($"{player.Ref} carried {taking} of {item} for building but they could not be taken.");
                left -= taking;
                if (left == 0)
                    break;
            }
        }

        return true;
    }

    // As the material's first item. A pack that is not there (the player left) gets nothing, which is said in the log.
    public void Give(OnlinePlayer player, MaterialBill bill)
    {
        if (bill.IsEmpty)
            return;

        if (!TryFindPack(player, out var pack))
        {
            logger.LogWarning("[CyrodiilRP] {Player} has no pack to be given {Bill} of building back.", player.Ref, bill);
            return;
        }

        foreach (var amount in bill.Amounts)
            inventories.Add(pack, new InventoryEntry(ItemsOf(MaterialOf(amount.Material)).First(), amount.Count, 0));
    }

    private int Count(OnlinePlayer player, MaterialSettings material) =>
        TryFindPack(player, out var pack) ? ItemsOf(material).Sum(item => inventories.CountCarried(pack, Stack(item, 1))) : 0;

    private MaterialSettings MaterialOf(string key) =>
        Materials.FirstOrDefault(each => each.Key == key) ?? throw new InvalidOperationException($"No building material is '{key}'.");

    // A custom item no mod defines is left out; a material none of whose items the server knows is a broken setup.
    private List<NetworkFormId> ItemsOf(MaterialSettings material)
    {
        var items = new List<NetworkFormId>();
        foreach (var item in material.Items)
        {
            if (MaterialItems.IsCustom(item, out var key))
            {
                if (customItems.TryGet(key, out var custom))
                    items.Add(custom);
            }
            else if (MaterialItems.IsForm(item, out var form))
            {
                items.Add(new FormId(form));
            }
            else
            {
                throw new InvalidOperationException($"'{item}' of material '{material.Key}' is no item; the settings' check lets none through.");
            }
        }

        if (items.Count == 0)
            throw new InvalidOperationException($"Material '{material.Key}' has no item this server knows: is the mod that makes '{string.Join(", ", material.Items)}' running?");
        return items;
    }

    private bool TryFindPack(OnlinePlayer player, out Equipment pack)
    {
        pack = default;
        if (!entities.TryLookup(player.Id, out MainCharacter main))
            return false;

        pack = EntityHandle.Of(main).As<Equipment>();
        return true;
    }

    private static ItemStackData Stack(NetworkFormId item, int count) => new()
    {
        BaseId = item,
        Count = count,
        Durability = InventoryEntry.NoInstanceOverride,
        Charge = InventoryEntry.NoInstanceOverride,
    };
}
