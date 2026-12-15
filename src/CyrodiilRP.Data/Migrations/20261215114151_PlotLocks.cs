using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlotLocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "plot_locks",
                columns: table => new
                {
                    plot_id = table.Column<long>(type: "bigint", nullable: false),
                    ref_id = table.Column<long>(type: "bigint", nullable: false),
                    locked_by_character_id = table.Column<long>(type: "bigint", nullable: false),
                    locked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plot_locks", x => new { x.plot_id, x.ref_id });
                    table.ForeignKey(
                        name: "fk_plot_locks_characters_locked_by_character_id",
                        column: x => x.locked_by_character_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plot_locks_plots_plot_id",
                        column: x => x.plot_id,
                        principalTable: "plots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_plot_locks_locked_by_character_id",
                table: "plot_locks",
                column: "locked_by_character_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plot_locks");
        }
    }
}
