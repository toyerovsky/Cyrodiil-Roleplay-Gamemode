using System.Numerics;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Props;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// Where the run's chest comes to lie on the ground under the spot the server asks about, tilted to it, found in this
// player's game, which has the dungeon's floor: the server cannot see it. Bodies and dropped weapons do not hold it up.
[Service]
internal sealed partial class DelveRests(RpcHandlers rpc, ILocalProps props)
{
    private const float Scale = 1f;

    // The spots around the asked one, a whole turn in this many steps.
    private const int SpotsAround = 8;

    private void Start() => rpc.DelveRestAsked += Find;

    private void Stop() => rpc.DelveRestAsked -= Find;

    // Tilted to the ground under the spot, else at a spot around it; else level on whatever ground is there, the spot first.
    private void Find(DelveRestAsk ask)
    {
        var spots = SpotsOf(ask);
        foreach (var spot in spots)
        {
            if (props.FindPreciseRest(ChestAt(ask, spot), spot, ask.Drop, ask.MostTilt, out var tilted) == PropRest.Rests)
            {
                rpc.SendDelveRestFound(tilted.Position.X, tilted.Position.Y, tilted.Position.Z, tilted.PitchFor(ask.StandYaw),
                    tilted.RollFor(ask.StandYaw), true);
                return;
            }
        }

        foreach (var spot in spots)
        {
            if (props.FindRest(ChestAt(ask, spot), spot, ask.Drop, out var level) == PropRest.Rests)
            {
                rpc.SendDelveRestFound(level.X, level.Y, level.Z, 0f, 0f, true);
                return;
            }
        }

        rpc.SendDelveRestFound(ask.From.X, ask.From.Y, ask.From.Z, 0f, 0f, false);
    }

    private static List<Vector3> SpotsOf(DelveRestAsk ask)
    {
        var spots = new List<Vector3> { ask.From };
        for (var step = 0; step < SpotsAround; step++)
        {
            var angle = step * 2.0 * Math.PI / SpotsAround;
            spots.Add(ask.From + new Vector3((float)(Math.Cos(angle) * ask.Around), (float)(Math.Sin(angle) * ask.Around), 0f));
        }

        return spots;
    }

    private static Prop ChestAt(DelveRestAsk ask, Vector3 spot) => new(ask.Asset, spot, new Vector3(0f, ask.Yaw, 0f), Scale);
}
