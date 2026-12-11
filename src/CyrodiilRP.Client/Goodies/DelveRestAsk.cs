using System.Numerics;

namespace CyrodiilRP.Client.Goodies;

// What the server asks DelveRests to find: the chest's box dropped from From, turned by Yaw, and the tilt for StandYaw.
internal sealed record DelveRestAsk(string Asset, Vector3 From, float Drop, float Yaw, float StandYaw, float MostTilt);
