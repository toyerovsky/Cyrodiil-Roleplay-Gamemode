using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class StaffDelve : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles
                SET permissions = array_append(permissions, 'adelve')
                WHERE name = 'admin' AND NOT ('adelve' = ANY(permissions));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles SET permissions = array_remove(permissions, 'adelve')
                WHERE name = 'admin';
                """);
        }
    }
}
