using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Dungeons;
using CyrodiilRP.Server.Party;
using CyrodiilRP.Server.Players;
using OblivionMP.SDK.Common.Archetypes;
using ReadyM.Api.Idents;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Zones;

[Service]
internal sealed partial class ZoneResolver(RpConfig config, OnlinePlayers online, Parties parties, DungeonRunRegistry dungeons, IEntities entities)
{
    private readonly ZoneMap _map = new(config.Zones);

    public ZoneDefinition? Find(ZoneCell cell) => _map.Find(cell);

    // All consumers read the cell's level here until the SDK supports a cell level component.
    public ZoneResolution? Resolve(ZoneCell cell)
    {
        // A dungeon with a run going is at the run's level, whatever is around it.
        if (dungeons.Find(cell.Dimension) is { } run)
            return new ZoneResolution(DungeonRules.Zone, run.Level);

        if (Find(cell) is not { } zone)
            return null;

        var lowest = zone.Mode switch
        {
            ZoneMode.Fixed or ZoneMode.Gradient => ZoneLevels.Minimum,
            ZoneMode.ScalesAbove or ZoneMode.PartyLowest => ZoneLevels.Lowest(
                online.All.Where(player => player.IsPlaying && TryLocate(player.Id, out var at) && at == cell), parties.MembersOf, ReadLevel),
        };
        return new ZoneResolution(zone, ZoneLevels.ForCell(zone, cell, lowest));
    }

    public bool TryLocate(PlayerId player, out ZoneCell cell)
    {
        if (entities.TryLookup(player, out MainCharacter main) && entities.TryGetScope(main, out Area area))
        {
            // Outside, the cell comes from where the character stands: the parent cell is the one the client last
            // reported, and stays behind when the server moves a character far (the spawn, a teleport).
            cell = area.FullAreaId.Area == GameSpace.Outside
                ? ZoneCell.AtOutside(main.Position) with { Dimension = area.FullAreaId.Dimension }
                : new ZoneCell(area.FullAreaId.Area, main.ParentCellKind, main.ParentCellX, main.ParentCellY, area.FullAreaId.Dimension);
            return true;
        }
        cell = default;
        return false;
    }

    public bool TryLocate(Npc npc, out ZoneCell cell)
    {
        // Npc.Cell is a handoff target, so the current cell comes from its entity scope.
        if (entities.TryGetScope(EntityHandle.Of(npc), out Cell scope))
        {
            cell = ZoneCell.From(scope.FullCellId);
            return true;
        }
        cell = default;
        return false;
    }

    // The character's own Oblivion level: zones never change how a character levels.
    private int? ReadLevel(OnlinePlayer player) => player.IsLive && entities.TryLookup(player.Id, out MainCharacter main) ? main.Level : null;
}
