using System.Collections.Immutable;
using System.Numerics;
using CyrodiilRP.Common.Goodies;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Dungeons;

// Zone: the zone the run belongs to, null for none. ChestRefId and Position: the chest the server made, 0 and none
// until it stands. Slain and Creatures: the run's spawned creatures dead and in all, as the progress last told them.
// Alive: the spawned creatures alive at the last look, by ref id, where they stood. Kill and Stood: the last kill and
// where it last stood alive. Spot: its corpse at the last look while Settling, then where the chest drops, which Try
// it is, and Asked the player whose game finds its rest there, while Placing. Yaw: how the chest is turned. Claimed: the
// characters (ReadyM ids) that took their share. Marked: the characters inside whose game shows the chest as it stands.
internal sealed record DelveChest(
    FullAreaId Area,
    DelveChestState State,
    string? Zone,
    DelveTier Tier,
    uint ChestRefId,
    Vector3 Position,
    bool SawCreatures,
    int Slain,
    int Creatures,
    long SinceMs,
    ImmutableDictionary<uint, Vector3> Alive,
    uint Kill,
    Vector3 Stood,
    Vector3 Spot,
    DelveRestTry Try,
    float Yaw,
    PlayerId Asked,
    ImmutableHashSet<Guid> Claimed,
    ImmutableHashSet<Guid> Marked);
