using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GamesPriveesEtOrdre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ordre",
                table: "custom_games",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "privee",
                table: "custom_games",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "privee",
                table: "best_of_series",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ordre",
                table: "custom_games");

            migrationBuilder.DropColumn(
                name: "privee",
                table: "custom_games");

            migrationBuilder.DropColumn(
                name: "privee",
                table: "best_of_series");
        }
    }
}
