using System.Numerics;

namespace CyrodiilRP.Server.Building;

// A piece on a plot and where it goes: its position and rotation (pitch, yaw and roll).
internal sealed record PieceMove(PlotObjectRecord Piece, Vector3 Position, Vector3 Rotation);
