using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Characters;
using CyrodiilRP.Server.Infrastructure;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using OblivionMP.SDK.Serverside;
using OblivionMP.SDK.Serverside.Ai;
using ReadyM.Api.Idents;
using ReadyM.Relay.Common.Oblivion;
using ReadyM.Relay.Common.Oblivion.ECS.Values;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Entities;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Zones;

// The guards of a safe road, one per configured patrol, each wandering around its spot in its cell. The cell saves its
// people, so a guard is found again by its origin; a missing or dead one is stood anew once a client masters the cell.
[Service]
internal sealed partial class ZoneGuards(IEntities entities, ServerRefIds refIds, RpConfig config, Timers timers, ILogger logger)
{
    // Our guards' origins, one per patrol, below the traders' and the stable's (0xFFFFFFF4 and up) and above the
    // foremen's (0xFFFFFF00 and up).
    public const uint FirstOrigin = 0xFFFFFFE0;
    public const int MostPatrols = 16;
    private const ushort Level = 15;

    private void Start() => timers.RunEvery("zones.guards", TimeSpan.FromSeconds(5), Keep);

    public static bool IsOurs(uint spawnerRefId) => spawnerRefId >= FirstOrigin && spawnerRefId < FirstOrigin + MostPatrols;

    private void Keep()
    {
        var patrols = config.Zones.Patrols;
        var standing = new Dictionary<uint, Npc>();
        var gone = new List<Npc>();
        foreach (var npc in entities.Query<Npc>())
        {
            if (!IsOurs(npc.SpawnerRefId))
                continue;
            var index = (int)(npc.SpawnerRefId - FirstOrigin);
            if (!config.Zones.Enabled || index >= patrols.Count || IsDead(npc) || !standing.TryAdd(npc.SpawnerRefId, npc.Keep()))
                gone.Add(npc.Keep());
        }

        foreach (var npc in gone)
        {
            var shape = npc;
            entities.Delete(in shape);
        }

        if (!config.Zones.Enabled)
            return;
        for (var index = 0; index < patrols.Count; index++)
        {
            if (!standing.ContainsKey(FirstOrigin + (uint)index))
                Place(index, patrols[index]);
        }
    }

    private void Place(int index, ZonePatrol patrol)
    {
        var home = new FullCellId(FullAreaId.InMain(GameSpace.Outside), OblivionCellIds.Exterior(patrol.Cell[0], patrol.Cell[1]));
        if (!entities.TryLookup(home, out Cell cell) || cell.MasterClient == PlayerId.Invalid)
            return;

        var spot = new System.Numerics.Vector3(patrol.Position[0], patrol.Position[1], patrol.Position[2]);
        var npc = entities.Create<Npc>(cell, cell.MasterClient);
        npc.RefId = refIds.Next();
        npc.SpawnerRefId = FirstOrigin + (uint)index;
        npc.BaseId = new FormId(patrol.NpcForm());
        npc.Position = spot;
        npc.Level = Level;
        var outfit = EntityHandle.Of(npc).As<Equipment>();
        foreach (var piece in patrol.Outfit)
            outfit.AddItems(WornClothes.CreateEntry(new FormId(ZoneMap.TryParseFormId(piece, out var form) ? form : 0)));
        AiIntents.Enqueue(npc, new AiIntentEntry
        {
            PackageType = AiPackageType.ExploreWander,
            LocationPosition = spot,
            Radius = patrol.Radius,
        });
        logger.LogInformation("[CyrodiilRP] zones.guard stood {Note} {Npc:X8} in {Cell}", patrol.Note, npc.RefId, home);
    }

    // The health the game reports is 0 until the master first sends it, which is not death.
    private static bool IsDead(Npc npc) => npc.HpBase > 0 && npc.Hp <= 0;
}
