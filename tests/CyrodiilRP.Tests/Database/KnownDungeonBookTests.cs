using CyrodiilRP.Data.Dungeons;
using Microsoft.EntityFrameworkCore;

namespace CyrodiilRP.Tests.Database;

public sealed class KnownDungeonBookTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = Seeds.Now;

    [Fact]
    public async Task A_dungeon_learned_is_read_back_by_its_area()
    {
        await pg.RunAsync(db => KnownDungeonBook.LearnAsync(db, "L_PersistentDungeon-1A2B3", Now, default));
        await pg.RunAsync(db => KnownDungeonBook.LearnAsync(db, "L_PersistentDungeon-1A2B4", Now, default));

        var known = await pg.RunAsync(db => KnownDungeonBook.ReadAllAsync(db, default));
        Assert.Contains("L_PersistentDungeon-1A2B3", known);
        Assert.Contains("L_PersistentDungeon-1A2B4", known);
    }

    [Fact]
    public async Task A_dungeon_learned_twice_keeps_the_first_time()
    {
        await pg.RunAsync(db => KnownDungeonBook.LearnAsync(db, "L_PersistentDungeon-2C19E", Now, default));
        await pg.RunAsync(db => KnownDungeonBook.LearnAsync(db, "L_PersistentDungeon-2C19E", Now.AddDays(1), default));

        var rows = await pg.RunAsync(db => db.KnownDungeons.Where(x => x.AreaId == "L_PersistentDungeon-2C19E").ToListAsync());
        Assert.Equal(Now, Assert.Single(rows).LearnedAt);
    }
}
