using System.Numerics;

namespace CyrodiilRP.Server.Dungeons;

// The run's last kill: the creature's ref id and where it last stood alive.
internal sealed record DelveKill(uint RefId, Vector3 Stood);
