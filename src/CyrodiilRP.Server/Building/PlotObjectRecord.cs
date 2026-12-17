using System.Numerics;
using CyrodiilRP.Data;

namespace CyrodiilRP.Server.Building;

// A plot_objects row as the server keeps it. Rotation: pitch, yaw and roll in degrees. RefId: the game's object it is, 0
// for a mesh. Collides: the mesh blocks whoever walks into it. PlacedByRef: who placed it, an account, or a home's own start
// (HomeStartRefs). Paid: the building materials paid for it, half of which come back when it is taken away.
internal sealed record PlotObjectRecord(long Id, long PlotId, string Piece, Vector3 Position, Vector3 Rotation, PlotObjectState State, uint RefId,
    bool Collides, string PlacedByRef, MaterialBill Paid);
