using System.Numerics;

namespace CyrodiilRP.Common.Building;

// Where the points of a flat in the world show on the screen. A camera takes a plane to the screen by a projective map,
// which the screen places of four of its points fix: here the ends of two crossed axes, (1, 0), (-1, 0), (0, 1) and
// (0, -1) along the flat. A whole ring then costs four projections by the game instead of one a point.
public readonly record struct PlaneProjection(float H11, float H12, float H13, float H21, float H22, float H23, float H31, float H32)
{
    private const int Unknowns = 8;
    private const float Singular = 1e-9f;

    // False when the four points cannot come from a plane in front of the view, three of them on one line.
    public static bool TryFit(Vector2 east, Vector2 west, Vector2 north, Vector2 south, out PlaneProjection projection)
    {
        projection = default;
        Vector2[] from = [Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY];
        Vector2[] to = [east, west, north, south];
        var rows = new double[Unknowns, Unknowns + 1];
        for (var point = 0; point < from.Length; point++)
        {
            double x = from[point].X, y = from[point].Y, u = to[point].X, v = to[point].Y;
            double[] across = [x, y, 1, 0, 0, 0, -u * x, -u * y, u];
            double[] down = [0, 0, 0, x, y, 1, -v * x, -v * y, v];
            for (var column = 0; column <= Unknowns; column++)
            {
                rows[point * 2, column] = across[column];
                rows[point * 2 + 1, column] = down[column];
            }
        }

        if (!TrySolve(rows, out var h))
            return false;

        projection = new PlaneProjection((float)h[0], (float)h[1], (float)h[2], (float)h[3], (float)h[4], (float)h[5], (float)h[6], (float)h[7]);
        return true;
    }

    // Where the point (a, b) of the flat shows. False for one behind the view, where the map turns over.
    public bool TryMap(float a, float b, out Vector2 screen)
    {
        var w = H31 * a + H32 * b + 1f;
        screen = default;
        if (w <= Singular)
            return false;

        screen = new Vector2((H11 * a + H12 * b + H13) / w, (H21 * a + H22 * b + H23) / w);
        return true;
    }

    // Gaussian elimination with the largest pivot of each column, on the augmented rows.
    private static bool TrySolve(double[,] rows, out double[] solution)
    {
        solution = new double[Unknowns];
        for (var column = 0; column < Unknowns; column++)
        {
            var pivot = column;
            for (var row = column + 1; row < Unknowns; row++)
            {
                if (Math.Abs(rows[row, column]) > Math.Abs(rows[pivot, column]))
                    pivot = row;
            }

            if (Math.Abs(rows[pivot, column]) < Singular)
                return false;

            for (var each = 0; each <= Unknowns; each++)
            {
                var held = rows[column, each];
                rows[column, each] = rows[pivot, each];
                rows[pivot, each] = held;
            }

            for (var row = 0; row < Unknowns; row++)
            {
                if (row == column)
                    continue;

                var factor = rows[row, column] / rows[column, column];
                for (var each = column; each <= Unknowns; each++)
                    rows[row, each] -= factor * rows[column, each];
            }
        }

        for (var row = 0; row < Unknowns; row++)
            solution[row] = rows[row, Unknowns] / rows[row, row];
        return true;
    }
}
