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

    private void Start() => rpc.DelveRestAsked += Find;

    private void Stop() => rpc.DelveRestAsked -= Find;

    private void Find(DelveRestAsk ask)
    {
        var chest = new Prop(ask.Asset, ask.From, new Vector3(0f, ask.Yaw, 0f), Scale);
        var found = props.FindPreciseRest(chest, ask.From, ask.Drop, ask.MostTilt, out var rest);
        rpc.SendDelveRestFound(rest.Position.X, rest.Position.Y, rest.Position.Z, rest.PitchFor(ask.StandYaw), rest.RollFor(ask.StandYaw),
            found == PropRest.Rests);
    }
}
