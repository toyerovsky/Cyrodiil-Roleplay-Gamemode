using CyrodiilRP.Server.Players;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside.Items;
using OblivionMP.SDK.Serverside.World;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.Relay.Common.Oblivion.Rpc;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Building;

// The building materials a builder has: in their pack, and in the chests of the plot they build on, outside and in its
// home, that stand loaded. What a piece costs, whether they have it, and taking it (the pack first, then the chests) and
// giving it back (into the pack). Every item of a material counts as it, so a pack of mixed stone bricks pays for stone.
// Update thread only.
[Service]
internal sealed partial class BuildingMaterials(
    Plots plots,
    Homes homes,
    WorldRefs refs,
    ICustomItems customItems,
    IEntities entities,
    Inventories inventories,
    ILogger logger)
{
    // The staff on duty build without paying.
    public static bool Pays(OnlinePlayer player) => player.DutySince is null;

    public IReadOnlyList<MaterialSettings> Materials => plots.Settings.Materials;

    public MaterialBill CostOf(Piece piece) => PieceCosts.CostOf(piece, PieceCosts.SizeOf(piece, plots.Catalog), plots.Settings.CostRules);

    public string NameOf(string material) =>
        Materials.FirstOrDefault(each => each.Key == material)?.Name ?? throw new InvalidOperationException($"No building material is '{material}'.");

    // What the builder has of every material, in the pack and the plot's chests together.
    public MaterialBill Held(OnlinePlayer player, PlotRecord plot)
    {
        var chests = ListChests(plot);
        return MaterialBill.Of(Materials.Select(material => new MaterialAmount(material.Key, ItemsOf(material).Sum(item =>
            (TryFindPack(player, out var pack) ? Count(pack, item) : 0) + chests.Sum(chest => Count(chest.As<ContainerItems>(), item))))));
    }

    // What the builder lacks of the bill: empty when they have all of it.
    public MaterialBill Missing(OnlinePlayer player, PlotRecord plot, MaterialBill bill)
    {
        var held = Held(player, plot);
        return MaterialBill.Of(bill.Amounts.Select(amount => amount with { Count = amount.Count - held.CountOf(amount.Material) }));
    }

    // All of it or none: false, with nothing taken, when anything is missing. The pack pays first, then each chest.
    public bool TryTake(OnlinePlayer player, PlotRecord plot, MaterialBill bill)
    {
        if (bill.IsEmpty)
            return true;

        if (!TryFindPack(player, out var pack) || !Missing(player, plot, bill).IsEmpty)
            return false;

        var chests = ListChests(plot);
        foreach (var amount in bill.Amounts)
        {
            var left = amount.Count;
            foreach (var item in ItemsOf(MaterialOf(amount.Material)))
            {
                left -= Take(pack, item, left, player.Ref);
                foreach (var chest in chests)
                    left -= Take(chest.As<ContainerItems>(), item, left, player.Ref);
            }

            if (left != 0)
                throw new InvalidOperationException($"{player.Ref} had {amount.Count} {amount.Material} for building, yet {left} could not be taken.");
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

    private int Count<T>(T inventory, NetworkFormId item) where T : struct, IInventory => inventories.CountCarried(inventory, Stack(item, 1));

    // As many as it holds, at most the most; how many were taken.
    private int Take<T>(T inventory, NetworkFormId item, int most, string builder) where T : struct, IInventory
    {
        var taking = Math.Min(most, Count(inventory, item));
        if (taking > 0 && !inventories.TryTake(inventory, Stack(item, taking)))
            throw new InvalidOperationException($"{builder} had {taking} of {item} for building but they could not be taken.");
        return taking;
    }

    // The containers placed on the plot outside and in its home, as they stand loaded. One not loaded holds nothing here.
    private List<Container> ListChests(PlotRecord building)
    {
        var outside = plots.FindOutside(building) ?? building;
        var home = outside.IsHome ? null : plots.FindHomeOf(outside.Id);
        var chests = new List<Container>();
        foreach (var plot in home is null ? [outside] : new[] { outside, home })
        {
            if (homes.DimensionOf(plot) is not { } dimension)
                continue;

            foreach (var piece in plots.ListOn(plot.Id))
            {
                if (piece.RefId != 0 && plots.Pieces.TryFind(piece.Piece, out var found) && found.Object == PieceObject.Container
                    && refs.TryFindContainer(piece.RefId, dimension, out var chest))
                    chests.Add(chest);
            }
        }

        return chests;
    }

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
