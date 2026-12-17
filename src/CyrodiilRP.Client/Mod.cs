using CyrodiilRP.Client.Admin;
using CyrodiilRP.Client.Auction;
using CyrodiilRP.Client.Gambling;
using CyrodiilRP.Client.Asks;
using CyrodiilRP.Client.Away;
using CyrodiilRP.Client.Bank;
using CyrodiilRP.Client.Building;
using CyrodiilRP.Client.Chat;
using CyrodiilRP.Client.Creator;
using CyrodiilRP.Client.Dice;
using CyrodiilRP.Client.Exchange;
using CyrodiilRP.Client.Fisher;
using CyrodiilRP.Client.Fishing;
using CyrodiilRP.Client.Guide;
using CyrodiilRP.Client.Interactions;
using CyrodiilRP.Client.Jobs;
using CyrodiilRP.Client.Lore;
using CyrodiilRP.Client.Goodies;
using CyrodiilRP.Client.Notebooks;
using CyrodiilRP.Client.Notices;
using CyrodiilRP.Client.Party;
using CyrodiilRP.Client.PlayerMenu;
using CyrodiilRP.Client.Specializations;
using CyrodiilRP.Client.Stable;
using CyrodiilRP.Client.Traders;
using CyrodiilRP.Client.Welcome;
using CyrodiilRP.Client.Zones;
using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.Cef.Rpc;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client;

[ModEntry]
internal sealed partial class Mod
{
    // The CEF registry finds page messages through ICefRpcHandler.
    private void Register(IDependencyRegistrar services)
    {
        services.RegisterMapping<ICefRpcHandler, ChatOverlay>();
        services.RegisterMapping<ICefRpcHandler, NameFormOverlay>();
        services.RegisterMapping<ICefRpcHandler, RadialOverlay>();
        services.RegisterMapping<ICefRpcHandler, ExchangeOverlay>();
        services.RegisterMapping<ICefRpcHandler, PartyOverlay>();
        services.RegisterMapping<ICefRpcHandler, AsksOverlay>();
        services.RegisterMapping<ICefRpcHandler, TraderOverlay>();
        services.RegisterMapping<ICefRpcHandler, ForemanOverlay>();
        services.RegisterMapping<ICefRpcHandler, BankOverlay>();
        services.RegisterMapping<ICefRpcHandler, AuctionOverlay>();
        services.RegisterMapping<ICefRpcHandler, FisherOverlay>();
        services.RegisterMapping<ICefRpcHandler, StableOverlay>();
        services.RegisterMapping<ICefRpcHandler, PlotSaleOverlay>();
        services.RegisterMapping<ICefRpcHandler, MentorOverlay>();
        services.RegisterMapping<ICefRpcHandler, BoardOverlay>();
        services.RegisterMapping<ICefRpcHandler, NotebookOverlay>();
        services.RegisterMapping<ICefRpcHandler, LootOverlay>();
        services.RegisterMapping<ICefRpcHandler, GamblingOverlay>();
        services.RegisterMapping<ICefRpcHandler, PlayerMenuOverlay>();
        services.RegisterMapping<ICefRpcHandler, DiceOverlay>();
        services.RegisterMapping<ICefRpcHandler, LoreOverlay>();
        services.RegisterMapping<ICefRpcHandler, AdminOverlay>();
        services.RegisterMapping<ICefRpcHandler, ArchitectOverlay>();
        services.RegisterMapping<ICefRpcHandler, FrozenOverlay>();
        services.RegisterMapping<ICefRpcHandler, WelcomeOverlay>();
        services.RegisterMapping<ICefRpcHandler, GuideOverlay>();
        services.RegisterMapping<ICefRpcHandler, AwayOverlay>();
        services.RegisterMapping<ICefRpcHandler, ZoneOverlay>();
        services.RegisterMapping<ICefRpcHandler, DelveOverlay>();
        services.RegisterMapping<ICefRpcHandler, FishingOverlay>();
        services.RegisterMapping<ICefRpcHandler, PresenceReports>();
    }

    private void Init(IDependencyResolver services) => services.Resolve<ILogger>().LogInformation("[CyrodiilRP] Client half up.");
}
