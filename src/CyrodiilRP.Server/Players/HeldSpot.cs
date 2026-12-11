using System.Numerics;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Players;

// Where one held character belongs: where it first stands still, two checks in a row. The first position the server has
// after a join or a load can be one the game never had: the world's origin for a character without a save, or the
// place of the save, which the game leaves when it loads the character at its spawn point (SDK 1.3). Put back there,
// a character fell through the ground and died.
internal sealed class HeldSpot
{
    // A step or a push is not worth a jolt back.
    public const float Slack = 150f;

    private HeldSpotState _state;
    private AreaId _area;
    private Vector3 _position;

    public HeldSpot(AreaId area, Vector3 position)
        : this(HeldSpotState.Moving, area, position)
    {
    }

    private HeldSpot(HeldSpotState state, AreaId area, Vector3 position) => (_state, _area, _position) = (state, area, position);

    // The player's game has just joined the area, and the server still has the position it had before.
    public static HeldSpot AfterJoin(AreaId area, Vector3 serverHad) => new(HeldSpotState.Unreported, area, serverHad);

    // A later hold takes the spot the character then stands still at.
    public void Release()
    {
        if (_state == HeldSpotState.Settled)
            _state = HeldSpotState.Moving;
    }

    // Where to put the character back, null where it may stay. In another area (a load) it starts over.
    public Vector3? Check(AreaId area, Vector3 position)
    {
        switch (_state)
        {
            case HeldSpotState.Unreported:
                if (area != _area || position != _position)
                    (_state, _area, _position) = (HeldSpotState.Moving, area, position);
                return null;
            case HeldSpotState.Moving:
                var isStill = area == _area && Vector3.Distance(position, _position) <= Slack;
                (_state, _area, _position) = (isStill ? HeldSpotState.Settled : HeldSpotState.Moving, area, position);
                return null;
            case HeldSpotState.Settled:
                if (area == _area)
                    return Vector3.Distance(position, _position) > Slack ? _position : null;

                (_state, _area, _position) = (HeldSpotState.Moving, area, position);
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(_state), _state, "Not a state of a held spot.");
        }
    }
}
