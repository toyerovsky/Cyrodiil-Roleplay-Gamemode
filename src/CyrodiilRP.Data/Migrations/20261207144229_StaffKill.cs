using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class StaffKill : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles
                SET permissions = array_append(permissions, 'akill')
                WHERE name = 'admin' AND NOT ('akill' = ANY(permissions));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles SET permissions = array_remove(permissions, 'akill')
                WHERE name = 'admin';
                """);
        }
    }
}
