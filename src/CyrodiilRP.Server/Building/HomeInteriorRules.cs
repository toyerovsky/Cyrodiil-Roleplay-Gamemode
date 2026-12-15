using System.Numerics;
using CyrodiilRP.Common.Building;

namespace CyrodiilRP.Server.Building;

// Which of the game's buildings a piece stands as, by the editor id of its form, so a home door leads into the shell of
// the nearest.
internal static class HomeInteriorRules
{
    private const string FormFolder = "/Game/Forms/";

    // A catalog prop by the editor id the catalog keeps, a piece of the drawer by its form's name in its asset
    // ("/Game/Forms/worldobjects/static/FarmHouse01.FarmHouse01"), null for a mesh with no form.
    public static string? BuildingOf(Piece piece, PropCatalog? catalog)
    {
        if (PropKeys.IsProp(piece.Key))
            return catalog is not null && catalog.Props.TryFind(piece.Key[PropKeys.Prefix.Length..], out var prop) ? prop.EditorId : null;

        if (!piece.Asset.StartsWith(FormFolder, StringComparison.Ordinal))
            return null;

        var name = piece.Asset[(piece.Asset.LastIndexOf('/') + 1)..];
        var dot = name.IndexOf('.');
        return dot > 0 ? name[..dot] : name;
    }

    // The doorway of a shell on the side of the house the door stands: the one whose town door stood nearest it on the
    // building, along the building's own axes. The first where none is known.
    public static int WayFor(Vector3 door, HomeBuilding house, IReadOnlyList<HouseShellDoorSettings> ways)
    {
        var yaw = -house.Yaw * MathF.PI / 180f;
        var offset = new Vector2(door.X - house.Position.X, door.Y - house.Position.Y);
        var local = new Vector2(offset.X * MathF.Cos(yaw) - offset.Y * MathF.Sin(yaw), offset.X * MathF.Sin(yaw) + offset.Y * MathF.Cos(yaw));
        var best = 0;
        var nearest = float.MaxValue;
        for (var index = 0; index < ways.Count; index++)
        {
            if (!ways[index].HasOutside)
                continue;

            var distance = Vector2.DistanceSquared(local, new Vector2(ways[index].OutsideX, ways[index].OutsideY));
            if (distance < nearest)
            {
                best = index;
                nearest = distance;
            }
        }

        return best;
    }

    // The shell of the building standing nearest the door, of those with one, null for none.
    public static HouseShellSettings? Nearest(Vector3 door, IEnumerable<HomeBuilding> buildings, IReadOnlyList<HouseShellSettings> shells)
    {
        var byBuilding = new Dictionary<string, HouseShellSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var shell in shells)
        {
            foreach (var building in shell.Buildings)
                byBuilding.TryAdd(building, shell);
        }

        return buildings
            .Where(building => byBuilding.ContainsKey(building.EditorId))
            .OrderBy(building => Vector3.DistanceSquared(building.Position, door))
            .Select(building => byBuilding[building.EditorId])
            .FirstOrDefault();
    }
}
