# Friflo: mod components push the engine's indexed components past bit 31

Throwaway branch. It adds one mixin, `FrifloEdgeProbe` (`src/CyrodiilRP.Common/FrifloEdge/`), and nothing else, to
show that the relay is one component away from crashing.

## The bug

In the Friflo fork in `readym-core-sdk` (as of oblivion-mod rp-framework 213066a2, Friflo 31819fac):

1. Mod components get struct indices first. `NativeAOT_PluginComponents.RegisterModComponent` numbers each one
   `schemaTypes.components.Count + 1` before the schema exists, so every loaded mod's components together take
   1..N, and the engine's own components follow at N + their position. The count is the total over all mods on the
   relay (the SDK's server half, Hunger and Thirst, Emotes, Jobs, CyrodiilRP, Quests, SnapshotLoader), not per mod.
2. An entity records the component indexes it is in as one bit per struct index in `EntityNode.isOwner`, an `int`
   (`EntityNode.cs:78`). `AbstractComponentIndex` takes its bit as `(int)types.bitSet.l0` (line 48).
3. On delete, `NodeTree.RemoveEntityReferences` (`NodeTree.cs:553`) does `schema.indexTypes.bitSet.l0 & isOwner`,
   a `long & int`.

Past bit 31 that goes wrong two ways:

- **Bit 31 crashes.** The indexed component at 31 sets the int's sign bit, the `long & int` sign-extends it, and the
  delete walks every indexed component above 31 as well. For one the entity does not have,
  `archetype.heapMap[structIndex]` is null and `ValueStructIndex.RemoveEntityFromIndex` throws a
  `NullReferenceException`.
- **Bit 32 and up is lost.** `(int)` cuts it to 0, so a deleted entity is never taken out of that index.

## Measured on CI 213066a2

Struct indices printed by the relay at schema creation (the snippet under `How to measure`):

| | Mod components | UniqueEntity | MetadataComponent | AreaScope | CellScope | DimensionScope |
|---|---|---|---|---|---|---|
| master today | 20 | 21 | 24 | 29 | 30 | **31** |
| this branch | 22 | 23 | 26 | **31** | **32** | **33** |

Today `DimensionScope` sits on bit 31 and nothing indexed is above it, so the sign extension finds nothing. One more
mod component anywhere puts `CellScope` on 31 and `DimensionScope` on 32. A mixin takes two indices, which is why the
probe moves everything by 2.

## How to reproduce

1. Build and install this branch on a relay from CI 213066a2: `./pack.ps1 -ServerDir <server>`.
2. Join, enter an interior (a dungeon), and leave it.
3. Confirmed 2026-12-11 on CI 213066a2 with this branch: the relay died on leaving the interior. Two steps:

   Entering and leaving, `ReleaseHeldInTransit` deletes an entity and the delete throws half way (logged, the relay
   goes on):

```
[ERR] Error executing pending action
System.NullReferenceException: Object reference not set to an instance of an object.
   at Friflo.Engine.ECS.Index.ValueStructIndex`2.RemoveEntityFromIndex(Int32, Archetype, Int32)
   at Friflo.Engine.ECS.EntityStore.RemoveEntityReferences(Entity, EntityNode&)
   at Friflo.Engine.ECS.EntityStore.DeleteNode(Entity)
   at Friflo.Engine.ECS.Entity.DeleteEntity()
   at ReadyM.Relay.Server.State.ServerState.ReleaseHeldInTransit(PlayerId)
   at ReadyM.Relay.Server.State.ServerState...OnActiveCellsChangedHandler...
   at ReadyM.Api.Helpers.PendingActionScheduler`1.PendingActionGroup`4.Update()
```

   A second later the CellScope index still hands out an entity that is gone, and the process ends on an unhandled
   exception (Windows Application log, .NET Runtime):

```
ReadyM.SDK.Exceptions.ComponentNotFoundException: Entity 8227 is gone or does not carry CellScopeComponent.
   at ReadyM.SDK.Archetypes.Core.Cell.get_MasterClient()
   at OblivionMP.SDK.Serverside.World.WorldRefs.IsCellMaster(FullCellId cellId, PlayerId player)
   at OblivionMP.SDK.Serverside.RpcHandlers.OnDiscoveredUnmappedActor(...)
   at OblivionMP.SDK.Serverside.RpcHandlers.OnServerRpcEventHandler(...)
   at ReadyM.Relay.Server.Sdk.Rpc.RpcApi...
```

Master (no probe) has not crashed this way in play on the CI build.

## How to measure

In `Friflo.Engine.ECS/src/ECS/Base/NativeAOT.cs`, `CreateSchema()`, replace `return CreateSchemaInternal();` with:

```csharp
var schema = CreateSchemaInternal();
for (int i = 1; i < schema.components.Length; i++)
    if (schema.components[i].IndexType != null || i == 1 || i == schema.components.Length - 1)
        Console.WriteLine($"DIAG struct {schema.components[i].StructIndex} {schema.components[i].Name} indexed={schema.components[i].IndexType != null}");
return schema;
```

Publish the relay (`dotnet publish -c Release -p:Aot=true --self-contained --runtime win-x64` in
`ReadyM.Relay.Server.Oblivion`), run it from the server folder and read the `DIAG` lines. The first indexed
component's index minus 1 is the mod component count.

## Ways to fix it

1. Number mod components after the engine's own, so the indexed ones keep low, fixed indices whatever the mods add.
   A local version of this is in `SchemaTypes.cs`, `ModComponentType.cs` and `EntitySchemaHolder.cs` (mod components
   then found by `ComponentKey`, not by the index `RegisterModComponent` returned).
2. Make `isOwner` and `indexBit` a `long`. This fixes the sign extension and moves the edge to 63; it only moves it.
3. Either way, throw at schema creation if an indexed component lands past the bits `isOwner` holds, so it fails at
   startup instead of on the first cell unload.
