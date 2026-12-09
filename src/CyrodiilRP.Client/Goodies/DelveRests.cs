using System.Numerics;
using OblivionMP.SDK;
using OblivionMP.SDK.Common.Props;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Goodies;

// Where the run's chest comes to rest under the spot the server asks about, found in this player's game, which has the
// dungeon's floor: the server cannot see it.
[Service]
internal sealed partial class DelveRests(RpcHandlers rpc, ILocalProps props)
{
    private const float Scale = 1f;

    private void Start() => rpc.DelveRestAsked += Find;

    private void Stop() => rpc.DelveRestAsked -= Find;

    private void Find(string asset, Vector3 from, float drop, float yaw)
    {
        var chest = new Prop(asset, from, new Vector3(0f, yaw, 0f), Scale);
        var found = props.FindRest(chest, from, drop, out var rest);
        rpc.SendDelveRestFound(rest.X, rest.Y, rest.Z, found == PropRest.Rests);
    }
}
