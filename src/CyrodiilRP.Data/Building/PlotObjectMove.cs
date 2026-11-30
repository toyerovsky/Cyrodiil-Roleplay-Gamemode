namespace CyrodiilRP.Data.Building;

// Where a piece on a plot goes: x, y and z in centimetres, its pitch, yaw and roll in degrees.
public sealed record PlotObjectMove(long ObjectId, float X, float Y, float Z, float Pitch, float Yaw, float Roll);
