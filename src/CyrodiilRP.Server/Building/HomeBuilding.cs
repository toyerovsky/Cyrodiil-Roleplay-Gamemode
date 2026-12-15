using System.Numerics;

namespace CyrodiilRP.Server.Building;

// A piece on a plot that is one of the game's buildings: its form's editor id, where it stands and its yaw in degrees.
internal sealed record HomeBuilding(string EditorId, Vector3 Position, float Yaw);
