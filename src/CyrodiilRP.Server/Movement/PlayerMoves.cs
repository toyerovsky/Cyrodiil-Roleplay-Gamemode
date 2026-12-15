using System.Numerics;
using Microsoft.Extensions.Logging;
using OblivionMP.SDK.Common.Archetypes;
using OblivionMP.SDK.Common.Events;
using ReadyM.Api.Idents;
using ReadyM.SDK.Archetypes.Core;
using ReadyM.SDK.Attributes;
using ReadyM.SDK.Events;
using ReadyM.SDK.Server.Entities;

namespace CyrodiilRP.Server.Movement;

// Every move of a player's character goes through here, never a write of its Transform elsewhere (CodeRulesTests).
[Service]
internal sealed partial class PlayerMoves(IEntities entities, INetworkedEvents events, ILogger logger)
{
    public PlayerMoveOutcome Teleport(PlayerId id, AreaId area, Vector3 position, float yaw)
    {
        if (!entities.TryLookup(id, out MainCharacter main) || !entities.TryLookup(id, out Player player))
            return PlayerMoveOutcome.NoCharacter;

        if (entities.TryGetScope(main, out Area scope) && MoveRules.IsWithinLoaded(scope.FullAreaId.Area, main.Position, area, position))
        {
            // Within the cells already loaded around the character: the small correction a direct write is for
#pragma warning disable READYM054
            main.Position = position;
#pragma warning restore READYM054
            main.Rotation = yaw;
            return PlayerMoveOutcome.Written;
        }

        logger.LogInformation("[CyrodiilRP] {Player} goes to {Area} {Position} by a teleport with a load.", id, area.ToManaged(), position);
        events.Raise(new PlayerTeleportEvent { Player = player, Area = area, Position = position, Rotation = yaw });
        return PlayerMoveOutcome.Loading;
    }

    public PlayerMoveOutcome Turn(PlayerId id, float yaw) =>
        entities.TryLookup(id, out MainCharacter main) && entities.TryGetScope(main, out Area scope)
            ? Teleport(id, scope.FullAreaId.Area, main.Position, yaw)
            : PlayerMoveOutcome.NoCharacter;
}
