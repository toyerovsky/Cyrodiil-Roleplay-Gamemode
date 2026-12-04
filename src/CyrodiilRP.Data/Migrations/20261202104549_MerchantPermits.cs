using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CyrodiilRP.Data.Migrations
{
    /// <inheritdoc />
    public partial class MerchantPermits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // What every faction and lot was before permits: no guild, a free seller, the house's old 5% cut.
            migrationBuilder.AddColumn<string>(
                name: "merchant_city",
                table: "factions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<int>(
                name: "cut_percent",
                table: "auction_lots",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "seller_city",
                table: "auction_lots",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "seller_tier",
                table: "auction_lots",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Free");

            migrationBuilder.AddCheckConstraint(
                name: "ck_auction_lots_seller",
                table: "auction_lots",
                sql: "cut_percent >= 0 AND cut_percent <= 50 AND (seller_tier = 'Guild') = (seller_city <> 'None')");

            // Every faction founded before there were kinds is a society
            migrationBuilder.AddColumn<string>(
                name: "category",
                table: "factions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Society");

            migrationBuilder.AddCheckConstraint(
                name: "ck_factions_charter",
                table: "factions",
                sql: "merchant_city = 'None' OR category = 'Merchants'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_factions_charter",
                table: "factions");

            migrationBuilder.DropColumn(
                name: "category",
                table: "factions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_auction_lots_seller",
                table: "auction_lots");

            migrationBuilder.DropColumn(
                name: "merchant_city",
                table: "factions");

            migrationBuilder.DropColumn(
                name: "cut_percent",
                table: "auction_lots");

            migrationBuilder.DropColumn(
                name: "seller_city",
                table: "auction_lots");

            migrationBuilder.DropColumn(
                name: "seller_tier",
                table: "auction_lots");
        }
    }
}
