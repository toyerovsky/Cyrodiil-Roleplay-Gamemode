using CyrodiilRP.Data;
using CyrodiilRP.Data.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CyrodiilRP.Tests.Database;

public sealed class StaffKillMigrationTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private const string BeforeKill = "20261202112858_Notebooks";
    private const string Kill = "20261207144229_StaffKill";
    private const string CustomPermission = "custom.permission";

    [Fact]
    public async Task Administrators_gain_the_kill_command_without_losing_custom_permissions()
    {
        var connection = await pg.CreateEmptyAsync();
        await using var db = new CyrodiilContextFactory(connection).Create();
        await db.GetService<IMigrator>().MigrateAsync(BeforeKill);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE staff_roles SET permissions = {new[] { StaffPermissions.Kick, CustomPermission }}
            WHERE name = {StaffRole.Admin}
            """);

        await db.GetService<IMigrator>().MigrateAsync(Kill);

        var permissions = await db.StaffRoles.AsNoTracking().Where(role => role.Name == StaffRole.Admin).Select(role => role.Permissions).SingleAsync();
        Assert.Equal([StaffPermissions.Kick, CustomPermission, StaffPermissions.Kill], permissions);
        var moderator = await db.StaffRoles.AsNoTracking().SingleAsync(role => role.Name == StaffRole.Moderator);
        Assert.DoesNotContain(StaffPermissions.Kill, moderator.Permissions);

        await db.GetService<IMigrator>().MigrateAsync(BeforeKill);
        permissions = await db.StaffRoles.AsNoTracking().Where(role => role.Name == StaffRole.Admin).Select(role => role.Permissions).SingleAsync();
        Assert.Equal([StaffPermissions.Kick, CustomPermission], permissions);
    }
}
