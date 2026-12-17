using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Faction;
using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Staff;
using Microsoft.Extensions.Logging;
using ReadyM.Api.DI;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Server;

[ModEntry]
internal sealed partial class Mod
{
    private void Init(IDependencyResolver services)
    {
        var persistence = services.Resolve<Persistence>();
        var roles = services.Resolve<StaffRoles>();
        var factions = services.Resolve<Factions>();
        var config = services.Resolve<RpConfig>();
        var logger = services.Resolve<ILogger>();
        config.Stable.RequireValid();
        config.Specializations.RequireValid();
        config.Away.RequireValid();
        config.NoticeBoards.Check();
        config.Gambling.Check();
        config.Lore.RequireValid();
        config.Auction.Check();
        config.Building.Check();
        config.Zones.RequireValid();
        config.Permits.Check();
        config.Notebooks.Check();
        config.Dungeons.RequireValid();
        config.Ground.RequireValid();
        config.Goodies.RequireValid(ItemCatalog.Shipped);
        config.Delve.RequireValid(ItemCatalog.Shipped);
        var migration = persistence.RequireSchema();
        roles.Load();
        factions.Load();
        logger.LogInformation("[CyrodiilRP] Server half up. Database at {Migration}, {Owners} owner account(s).",
            migration, config.Owners.Count);
    }
}
