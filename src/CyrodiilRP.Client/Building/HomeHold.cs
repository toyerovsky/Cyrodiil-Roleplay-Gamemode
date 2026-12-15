using OblivionMP.SDK;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// The server holds the character still where they came into a home while its shell stands: the first move key lets them
// go. Game thread only.
[Service]
internal sealed partial class HomeHold(RpcHandlers rpc, IInput input)
{
    private bool _held;

    private void Start() => rpc.HomeHeld += OnHeld;

    private void Stop() => rpc.HomeHeld -= OnHeld;

    private void OnHeld() => _held = true;

    private void Update()
    {
        if (!_held || input.MoveAxis == System.Numerics.Vector2.Zero)
            return;

        _held = false;
        rpc.SendHomeLetGo();
    }
}
