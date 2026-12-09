using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class StaffClear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles
                SET permissions = array_append(permissions, 'aclear')
                WHERE name = 'admin' AND NOT ('aclear' = ANY(permissions));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE staff_roles SET permissions = array_remove(permissions, 'aclear')
                WHERE name = 'admin';
                """);
        }
    }
}
