using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlotHomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_plots_size",
                table: "plots");

            migrationBuilder.AddColumn<long>(
                name: "home_of",
                table: "plots",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "interior",
                table: "plots",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "home_visits",
                columns: table => new
                {
                    character_id = table.Column<long>(type: "bigint", nullable: false),
                    plot_id = table.Column<long>(type: "bigint", nullable: false),
                    entered_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_home_visits", x => x.character_id);
                    table.ForeignKey(
                        name: "fk_home_visits_characters_character_id",
                        column: x => x.character_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_home_visits_plots_plot_id",
                        column: x => x.plot_id,
                        principalTable: "plots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_plots_home_of",
                table: "plots",
                column: "home_of",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_plots_home",
                table: "plots",
                sql: "(home_of IS NULL) = (interior IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plots_size",
                table: "plots",
                sql: "height > 0 AND (home_of IS NOT NULL OR (width > 0 AND depth > 0))");

            migrationBuilder.CreateIndex(
                name: "ix_home_visits_plot_id",
                table: "home_visits",
                column: "plot_id");

            migrationBuilder.AddForeignKey(
                name: "fk_plots_plots_home_of",
                table: "plots",
                column: "home_of",
                principalTable: "plots",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_plots_plots_home_of",
                table: "plots");

            migrationBuilder.DropTable(
                name: "home_visits");

            migrationBuilder.DropIndex(
                name: "ix_plots_home_of",
                table: "plots");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plots_home",
                table: "plots");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plots_size",
                table: "plots");

            migrationBuilder.DropColumn(
                name: "home_of",
                table: "plots");

            migrationBuilder.DropColumn(
                name: "interior",
                table: "plots");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plots_size",
                table: "plots",
                sql: "width > 0 AND depth > 0 AND height > 0");
        }
    }
}
