using System.Numerics;

namespace CyrodiilRP.Server.Building;

// Where a piece of a group moved together goes, as a game sent it. Rotation is pitch, yaw and roll.
internal sealed record GroupSpot(long PieceId, Vector3 Position, Vector3 Rotation);
