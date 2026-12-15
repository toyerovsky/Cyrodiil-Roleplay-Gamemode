using CyrodiilRP.Server.Dungeons;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Events;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Events;
using CyrodiilRP.Server.Players;

namespace CyrodiilRP.Server.Zones;

// The zone, not the player's level, makes its creatures tough: their damage is multiplied and damage to them divided by
// the zone's multipliers, and a creature the game placed by hand in a strong zone takes the fixed multipliers on top.
[Service]
internal sealed partial class ZoneDamage(ZoneResolver resolver, DungeonRunRegistry dungeons, RpConfig config, OnlinePlayers online, ILogger logger)
{
    [EventHandler(Stage.Filter)]
    public void AdjustDamage(ref HealthChangedEvent change, EventContext context)
    {
        if (change.Amount >= 0 || change.Attacker is not { } attacker)
            return;

        var reported = change.Amount;
        if (attacker.TryAs(out Npc strikingNpc) && change.Victim.TryAs(out MainCharacter _))
            change.Amount = Adjust(change.Amount, true, strikingNpc);
        else if (attacker.TryAs(out MainCharacter _) && change.Victim.TryAs(out Npc struckNpc))
            change.Amount = Adjust(change.Amount, false, struckNpc);
        else
            return;

        if (config.Dungeons.LogHits)
            logger.LogInformation("[CyrodiilRP] dungeons.hit {Who}: {Reported:0.##} became {Applied:0.##}.",
                attacker.TryAs(out Npc _) ? "creature on player" : "player on creature", reported, change.Amount);
    }

    private float Adjust(float amount, bool npcAttacks, Npc npc)
    {
        if (!resolver.TryLocate(npc, out var cell))
            return amount;
        if (dungeons.Find(cell.Dimension) is { } run)
            return DungeonRules.Strength(amount, npcAttacks, run.Characters, config.Dungeons);
        if (!config.Zones.Enabled || resolver.Resolve(cell) is not { } resolution)
            return amount;
        var players = online.All.Count(other => other.IsLive && other.IsPlaying && resolver.TryLocate(other.Id, out var at) && at == cell);
        var placed = config.Zones.FixedStrength;
        var byHand = placed.Applies(npc.BaseId.FormId.Value, resolution.Level);
        return ZoneLevels.Strength(amount, npcAttacks, resolution.Zone.NpcHealth * (byHand ? placed.Health : 1),
            resolution.Zone.NpcDamage * (byHand ? placed.Damage : 1), players, config.Zones);
    }
}
