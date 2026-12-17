using Microsoft.EntityFrameworkCore;

namespace CyrodiilRP.Data.Dungeons;

public static class KnownDungeonBook
{
    public static Task<List<string>> ReadAllAsync(CyrodiilContext db, CancellationToken ct) =>
        db.KnownDungeons.AsNoTracking().Select(x => x.AreaId).ToListAsync(ct);

    // A dungeon learned twice keeps the first time.
    public static async Task LearnAsync(CyrodiilContext db, string areaId, DateTimeOffset at, CancellationToken ct)
    {
        if (await db.KnownDungeons.AnyAsync(x => x.AreaId == areaId, ct))
            return;

        db.KnownDungeons.Add(new KnownDungeon { AreaId = areaId, LearnedAt = at });
        await db.SaveChangesAsync(ct);
    }
}
