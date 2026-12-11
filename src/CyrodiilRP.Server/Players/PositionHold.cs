using CyrodiilRP.Server.Movement;
using OblivionMP.SDK.Common.Archetypes;
using ReadyM.Api.Idents;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Players;

// Puts back a character that moved anyway, pushed or by a game that did not listen (HeldSpot). Only a player whose game
// has joined an area since it connected is held: before that the server has only the place of the save.
internal sealed class PositionHold(Proximity proximity, IEntities entities, PlayerMoves moves)
{
    private readonly Dictionary<PlayerId, HeldSpot> _spots = [];

    public void Join(PlayerId id)
    {
        if (proximity.TryLocate(id, out var area, out var position))
            _spots[id] = HeldSpot.AfterJoin(area, position);
        else
            _spots.Remove(id);
    }

    public void Release(PlayerId id)
    {
        if (_spots.TryGetValue(id, out var spot))
            spot.Release();
    }

    public void Forget(PlayerId id) => _spots.Remove(id);

    // A put back that loads holds nothing until the game joins the area again: the server's position is the old one until
    // then, and putting the character back each second would stack loads.
    public void Keep(PlayerId id)
    {
        if (_spots.TryGetValue(id, out var spot)
            && proximity.TryLocate(id, out var area, out var position)
            && spot.Check(area, position) is { } back
            && entities.TryLookup(id, out MainCharacter main)
            && moves.Teleport(id, area, back, main.Rotation) == PlayerMoveOutcome.Loading)
            _spots.Remove(id);
    }
}
