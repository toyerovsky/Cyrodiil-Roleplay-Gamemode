using CyrodiilRP.Server.Infrastructure;
using CyrodiilRP.Server.Traders;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Common.Events;
using OblivionMP.SDK.Serverside.Items;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Events;

namespace CyrodiilRP.Server.Goodies;

// An enemy a player kills carries a goodie box to be looted from its body, once in goodies.dropChance.
[Service]
internal sealed partial class GoodieDrops(GoodieBoxes boxes, Inventories inventories, Timers timers, RpConfig config, ILogger logger)
{
    private const string LootJob = "goodies.loot";

    // The client that runs the enemy reports its inventory as a whole list, and at death the game drops the enemy's
    // weapon out of it. A box written into the server's list before that list arrives is lost under it, so it waits.
    private static readonly TimeSpan PutInAfter = TimeSpan.FromSeconds(1);

    // The enemies not known dead when a hit was checked, so only the hit that kills counts, not a later one on the
    // body. Health reads 0 until the enemy's client first reports it, which is not death.
    private readonly HashSet<uint> _aliveWhenHit = [];

    [EventHandler(Stage.Validate)]
    public void NoteAlive(in HealthChangedEvent change, EventContext context)
    {
        if (change.Amount < 0 && !change.Victim.IsDead && change.Victim.TryAs(out Npc npc))
            _aliveWhenHit.Add(npc.RefId);
    }

    [EventHandler(Stage.Observe)]
    public void LootOnKill(in HealthChangedEvent change, EventContext context)
    {
        if (!change.Victim.TryAs(out Npc npc) || !_aliveWhenHit.Remove(npc.RefId) || !change.Victim.IsDead)
            return;

        if (change.Attacker is not { } attacker || !attacker.TryAs(out MainCharacter killer) || TraderRules.IsOurs(npc.SpawnerRefId))
            return;

        var roll = Random.Shared.NextDouble();
        logger.LogInformation("[CyrodiilRP] Enemy {RefId:X8} fell to {Player}: rolled {Roll:0.000} for a goodie box, under {Chance} carries one.",
            npc.RefId, killer.PlayerId, roll, config.Goodies.DropChance);
        if (roll >= config.Goodies.DropChance)
            return;

        var refId = npc.RefId;
        var body = EntityHandle.Of(npc);
        timers.RunAfter(LootJob, PutInAfter, () => PutIn(refId, body));
    }

    private void PutIn(uint refId, EntityHandle body)
    {
        if (!boxes.TryFind(out var box) || !body.IsAlive() || !body.TryAs(out Equipment equipment))
        {
            logger.LogWarning("[CyrodiilRP] Enemy {RefId:X8} rolled a goodie box, but it or the box is gone now.", refId);
            return;
        }

        inventories.Add(equipment, new InventoryEntry(box, 1, 0));
        logger.LogInformation("[CyrodiilRP] Enemy {RefId:X8} carries a goodie box to be looted.", refId);
    }
}
