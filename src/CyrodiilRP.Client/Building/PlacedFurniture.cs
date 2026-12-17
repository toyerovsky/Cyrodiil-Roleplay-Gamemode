using System.Numerics;

namespace CyrodiilRP.Client.Building;

// A piece of the catalogue (by its key) standing, or about to, at a spot turned by a yaw in degrees.
internal sealed record PlacedFurniture(string Key, Vector3 Position, float Yaw);
