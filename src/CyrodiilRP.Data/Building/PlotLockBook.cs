using Microsoft.EntityFrameworkCore;

namespace CyrodiilRP.Data.Building;

public static class PlotLockBook
{
    public static Task<List<PlotLock>> LoadAsync(CyrodiilContext db, CancellationToken ct) =>
        db.PlotLocks.AsNoTracking().ToListAsync(ct);

    // A lock locked twice keeps the first time and who locked it.
    public static async Task LockAsync(CyrodiilContext db, PlotLock locked, CancellationToken ct)
    {
        if (await db.PlotLocks.AnyAsync(x => x.PlotId == locked.PlotId && x.RefId == locked.RefId, ct))
            return;

        db.PlotLocks.Add(locked);
        await db.SaveChangesAsync(ct);
    }

    public static Task UnlockAsync(CyrodiilContext db, long plotId, long refId, CancellationToken ct) =>
        db.PlotLocks.Where(x => x.PlotId == plotId && x.RefId == refId).ExecuteDeleteAsync(ct);
}
