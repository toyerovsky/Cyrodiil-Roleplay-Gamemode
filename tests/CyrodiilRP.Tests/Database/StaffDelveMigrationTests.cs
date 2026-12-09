using CyrodiilRP.Data;
using CyrodiilRP.Data.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CyrodiilRP.Tests.Database;

public sealed class StaffDelveMigrationTests(PostgresFixture pg) : IClassFixture<PostgresFixture>
{
    private const string BeforeDelve = "20261207144229_StaffKill";
    private const string Delve = "20261207153656_StaffDelve";
    private const string CustomPermission = "custom.permission";

    [Fact]
    public async Task Administrators_gain_the_delve_command_without_losing_custom_permissions()
    {
        var connection = await pg.CreateEmptyAsync();
        await using var db = new CyrodiilContextFactory(connection).Create();
        await db.GetService<IMigrator>().MigrateAsync(BeforeDelve);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE staff_roles SET permissions = {new[] { StaffPermissions.Kick, CustomPermission }}
            WHERE name = {StaffRole.Admin}
            """);

        await db.GetService<IMigrator>().MigrateAsync(Delve);

        var permissions = await db.StaffRoles.AsNoTracking().Where(role => role.Name == StaffRole.Admin).Select(role => role.Permissions).SingleAsync();
        Assert.Equal([StaffPermissions.Kick, CustomPermission, StaffPermissions.Delve], permissions);
        var moderator = await db.StaffRoles.AsNoTracking().SingleAsync(role => role.Name == StaffRole.Moderator);
        Assert.DoesNotContain(StaffPermissions.Delve, moderator.Permissions);

        await db.GetService<IMigrator>().MigrateAsync(BeforeDelve);
        permissions = await db.StaffRoles.AsNoTracking().Where(role => role.Name == StaffRole.Admin).Select(role => role.Permissions).SingleAsync();
        Assert.Equal([StaffPermissions.Kick, CustomPermission], permissions);
    }
}
