using System.Numerics;

namespace CyrodiilRP.Server.Building;

// Where a character is put, and the way they face, in degrees.
internal readonly record struct HomeSpot(Vector3 Position, float Yaw);
