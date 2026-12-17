using System.Numerics;

namespace CyrodiilRP.Common.Building;

// Where the game docks a character on a piece of furniture, as the Construction Set shows it: along the furniture's own
// axes in centimetres, the way the character faces in degrees, and what the game does there (Kind: 1 to 4 lie down, 11 to
// 14 sit), which also names the game's own marker mesh for it. tools/building/make_furniture_markers.py reads them.
public sealed record FurnitureMarker(Vector3 Offset, float Yaw, int Kind)
{
    public static readonly IReadOnlySet<int> Kinds = new HashSet<int> { 1, 2, 3, 4, 11, 12, 13, 14 };

    // The game's own marker mesh for a kind.
    public static string AssetOf(int kind) =>
        Kinds.Contains(kind)
            ? $"/Game/ArtOriginal/meshes/SM_furnituremarker{kind:00}_editormarker.SM_furnituremarker{kind:00}_editormarker"
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "No furniture marker of the game is of that kind.");

    // Where it stands for furniture standing at the spot, turned by the yaw (degrees, about the vertical).
    public Vector3 PositionAt(Vector3 piece, float pieceYaw)
    {
        var turn = pieceYaw * MathF.PI / 180f;
        var (sin, cos) = MathF.SinCos(turn);
        return piece + new Vector3(Offset.X * cos - Offset.Y * sin, Offset.X * sin + Offset.Y * cos, Offset.Z);
    }

    public float YawAt(float pieceYaw) => pieceYaw + Yaw;
}
