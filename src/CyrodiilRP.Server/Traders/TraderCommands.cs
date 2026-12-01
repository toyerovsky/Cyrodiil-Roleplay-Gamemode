using CyrodiilRP.Data.Staff;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Commands;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Interactions;
using CyrodiilRP.Server.Localization;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside.Spawners;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Traders;

// /anpc stands the mode's people (a trader of a shop, a banker, a stablemaster, a mentor, the registrar, an auctioneer or a
// fisher), takes one away and lists them.
[Service]
internal sealed partial class TraderCommands(
    CommandRegistry commands,
    IEntities entities,
    TraderSpots spots,
    TraderNpcs npcs,
    TraderShops shops,
    Audit audit,
    Fire fire)
{
    private const string PlaceAction = "trader.place";
    private const string RemoveAction = "trader.remove";
    private const string Here = "here";
    private const string Trader = "trader";
    private const string Banker = "banker";
    private const string Stable = "stable";
    private const string Mentor = "mentor";
    private const string Registrar = "registrar";
    private const string Auctioneer = "auctioneer";
    private const string Fisher = "fisher";
    private const string WarriorPath = "warrior";
    private const string MagePath = "mage";
    private const string SupportPath = "support";
    private const string Remove = "remove";
    private const string List = "list";
    private const string ShopSeparator = ", ";

    private void Start() => commands.AddStaff(StaffPermissions.Npc, TraderText.CmdNpc, Run, needsCharacter: true);

    private void Run(CommandCall call)
    {
        switch (call.Words.Count > 0 ? call.Words[0] : string.Empty)
        {
            case Here:
                Place(call);
                break;

            case Remove:
                Take(call);
                break;

            case List:
                ListSpots(call);
                break;

            default:
                call.Refuse(TraderText.CmdNpc);
                break;
        }
    }

    private void Place(CommandCall call)
    {
        if (ReadShop(call) is not { } shop)
            return;

        if (!entities.TryLookup(call.Sender.Id, out MainCharacter main) || !entities.TryGetScope(main, out Area area))
        {
            call.Refuse(TraderText.NotInWorld);
            return;
        }

        // After a far teleport the game can leave the character's cell behind for a while: a trader made in that cell
        // would never get a body.
        var parent = main.As<ParentCell>();
        var position = main.Position;
        if (parent.Kind == ParentCellKind.Exterior)
        {
            var seen = OblivionCellIds.Exterior(parent.X, parent.Y);
            var here = GameSpace.ToExteriorCell(position);
            if (seen != here)
            {
                call.Refuse(TraderText.NotSettled(seen: seen.ToManaged(), here: here.ToManaged()));
                return;
            }
        }

        var cell = parent.ToFullCellId(area.FullAreaId);
        var yaw = main.Rotation;
        var by = call.Sender;
        fire.Run(PlaceAction, async () =>
        {
            TraderSpotRecord spot;
            try
            {
                spot = await spots.AddAsync(shop, cell.AreaId.ToManaged(), cell.CellId.ToManaged(), position, yaw, by.Ref);
            }
            catch (Exception)
            {
                // The writer logged it.
                if (by.IsLive)
                    call.Refuse(TraderText.PlaceFailed);

                return;
            }

            audit.Log(PlaceAction, by.Ref, null, new SpotDetails(spot.Id, shop, spot.Area, spot.Cell));
            if (by.IsLive)
                call.Reply(spot.Kind switch
                {
                    TraderSpotKind.Shop => TraderText.Placed(shop, spot.Id),
                    TraderSpotKind.Banker => TraderText.PlacedBanker(spot.Id),
                    TraderSpotKind.Stablemaster => TraderText.PlacedStablemaster(spot.Id),
                    TraderSpotKind.WarriorMentor or TraderSpotKind.MageMentor or TraderSpotKind.SupportMentor =>
                        TraderText.PlacedMentor(spot.Shop, spot.Id),
                    TraderSpotKind.Registrar => TraderText.PlacedRegistrar(spot.Id),
                    TraderSpotKind.Auctioneer => TraderText.PlacedAuctioneer(spot.Id),
                    TraderSpotKind.Fisher => TraderText.PlacedFisher(spot.Id),
                });
        });
    }

    // The shop of the spot to make: a trader's own, the bank for a banker or the stable for a stablemaster. Null once the
    // call is refused.
    private static string? ReadShop(CommandCall call)
    {
        switch (call.Words.Count > 1 ? call.Words[1] : string.Empty)
        {
            case Banker:
                return TraderRules.BankShop;

            case Stable:
                return TraderRules.StableShop;

            case Registrar:
                return TraderRules.RegistrarShop;

            case Auctioneer:
                return TraderRules.AuctionShop;

            case Fisher:
                return TraderRules.FisherShop;

            case Mentor:
                switch (call.Words.Count > 2 ? call.Words[2] : string.Empty)
                {
                    case WarriorPath:
                        return TraderRules.WarriorMentorShop;
                    case MagePath:
                        return TraderRules.MageMentorShop;
                    case SupportPath:
                        return TraderRules.SupportMentorShop;
                    default:
                        call.Refuse(TraderText.UnknownPath);
                        return null;
                }

            case Trader:
                var shop = call.Words.Count > 2 ? call.Words[2] : string.Empty;
                if (WareCatalog.Shipped.FindShop(shop) is not null)
                    return shop;

                call.Refuse(TraderText.UnknownShop(shop, string.Join(ShopSeparator, WareCatalog.Shipped.Shops.Select(s => s.Name))));
                return null;

            default:
                call.Refuse(TraderText.CmdNpc);
                return null;
        }
    }

    private void Take(CommandCall call)
    {
        if (npcs.FindNearestInFront(call.Sender, InteractionMenu.Reach, InteractionMenu.ConeDegrees, out _) is not { } spot)
        {
            call.Refuse(TraderText.NoneInFront);
            return;
        }

        // Written first: a spot taken from memory but left in the database would come back after a restart.
        var by = call.Sender;
        fire.Run(RemoveAction, async () =>
        {
            bool removed;
            try
            {
                removed = await spots.RemoveAsync(spot);
            }
            catch (Exception)
            {
                // The writer logged it.
                if (by.IsLive)
                    call.Refuse(TraderText.RemoveFailed(spot.Id));

                return;
            }

            if (removed)
            {
                shops.CloseAt(spot);
                npcs.Remove(spot);
                audit.Log(RemoveAction, by.Ref, null, new SpotDetails(spot.Id, spot.Shop, spot.Area, spot.Cell));
            }

            if (by.IsLive)
                call.Reply(TraderText.Removed(spot.Id));
        });
    }

    private void ListSpots(CommandCall call)
    {
        if (spots.All.Count == 0)
        {
            call.Reply(TraderText.ListEmpty);
            return;
        }

        foreach (var spot in spots.All)
            call.Reply(TraderText.ListEntry(spot.Id, spot.Shop, spot.Area, spot.Home.CellId.ToManaged(), (int)spot.Position.X, (int)spot.Position.Y, (int)spot.Position.Z));
    }

    private sealed record SpotDetails(long Spot, string Shop, string Area, string Cell);
}
