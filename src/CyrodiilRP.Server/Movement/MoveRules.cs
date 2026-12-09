using System.Numerics;
using CyrodiilRP.Server.Admin;
using CyrodiilRP.Server.Dungeons;
using ReadyM.Api.Idents;

namespace CyrodiilRP.Server.Movement;

// The SDK lets the server write a position only within the 3x3 cells around where a thing stands, the cells loaded with
// it. Farther, the game and the server would hold it in different cells, so a player goes there by a teleport with a load
// and an object not at all.
internal static class MoveRules
{
    public const int LoadedCellsAround = 1;

    // An interior is one cell, so anywhere in the same interior is within it.
    public static bool IsWithinLoaded(AreaId fromArea, Vector3 from, AreaId toArea, Vector3 to) =>
        fromArea == toArea
        && (DungeonRules.IsInterior(toArea)
            || GameSpace.AreNear(GameSpace.ToExteriorCell(from), GameSpace.ToExteriorCell(to), LoadedCellsAround));
}
