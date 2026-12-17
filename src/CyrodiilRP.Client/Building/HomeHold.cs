using System.Numerics;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK;
using OblivionMP.SDK.Archetypes.Mixins;
using OblivionMP.SDK.Common.Archetypes.Mixins;
using ReadyM.SDK.Attributes;

namespace CyrodiilRP.Client.Building;

// The server holds the character still where they came into a home while its shell stands: the first move key lets them
// go. The game freezes the character wherever it has it when the hold comes, which may be after it fell through a shell
// not standing yet, so while frozen it is put back on the spot the server named.
// The character's position reads its move a few frames late: a correction judged again before the reading moves would be
// applied twice, and the character blinks above and below the spot. So after one, the next waits for the reading to
// change (or a second), and a few are the most a hold makes. Game thread only.
[Service]
internal sealed partial class HomeHold(RpcHandlers rpc, IInput input, IPlayers players, ILocalCharacter character, ILogger logger)
{
    // A drift this small is the game settling the capsule, not a fall.
    private const float Slack = 20f;

    // The reading has caught up with a correction once it moved this far from where it was.
    private const float ReadingMoved = 1f;

    private const float LongestWaitSeconds = 1f;

    private const int MostCorrections = 5;

    private HeldAt? _held;

    private void Start() => rpc.HomeHeld += OnHeld;

    private void Stop() => rpc.HomeHeld -= OnHeld;

    private void OnHeld(Vector3 spot) => _held = new HeldAt(spot, MovedFrom: null, WaitUntil: 0f, Corrections: 0);

    private void Update()
    {
        if (_held is not { } held)
            return;

        if (input.MoveAxis != Vector2.Zero)
        {
            _held = null;
            rpc.SendHomeLetGo();
            return;
        }

        if (held.Corrections >= MostCorrections || players.LocalPlayer is not { IsFrozen: true } || players.LocalMainCharacter is not { } me
            || me.Pawn == IntPtr.Zero)
            return;

        var now = Time.Elapsed;
        var reading = me.Position;
        if (held.MovedFrom is { } from && Vector3.Distance(reading, from) < ReadingMoved && now < held.WaitUntil)
            return;

        var off = held.Spot - reading;
        if (off.Length() <= Slack)
        {
            _held = held with { MovedFrom = null };
            return;
        }

        if (!character.MoveBy(off))
            return;

        _held = held with { MovedFrom = reading, WaitUntil = now + LongestWaitSeconds, Corrections = held.Corrections + 1 };
        logger.LogInformation("[CyrodiilRP] Held in a home: put back on the spot {Spot} from {Position}, {Below:0} cm below it (correction {Count}).",
            held.Spot, reading, off.Z, held.Corrections + 1);
    }

    // MovedFrom: the reading when the last correction was made, null once it caught up. WaitUntil: in Time.Elapsed seconds.
    private sealed record HeldAt(Vector3 Spot, Vector3? MovedFrom, float WaitUntil, int Corrections);
}
