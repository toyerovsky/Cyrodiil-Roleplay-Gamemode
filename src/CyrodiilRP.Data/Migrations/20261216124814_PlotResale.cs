using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlotResale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // An owned plot was never offered by its owner: ForSale now means it is.
            migrationBuilder.Sql("UPDATE plots SET for_sale = false WHERE owner_character_id IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: before, an owned plot's for_sale was read by nothing.
        }
    }
}
