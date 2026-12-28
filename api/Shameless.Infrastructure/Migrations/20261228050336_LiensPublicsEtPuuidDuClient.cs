using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LiensPublicsEtPuuidDuClient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "puuid_client",
                table: "players",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lien_public",
                table: "custom_games",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "lien_public",
                table: "best_of_series",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_players_puuid_client",
                table: "players",
                column: "puuid_client");

            migrationBuilder.CreateIndex(
                name: "ix_custom_games_lien_public",
                table: "custom_games",
                column: "lien_public",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_best_of_series_lien_public",
                table: "best_of_series",
                column: "lien_public",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_players_puuid_client",
                table: "players");

            migrationBuilder.DropIndex(
                name: "ix_custom_games_lien_public",
                table: "custom_games");

            migrationBuilder.DropIndex(
                name: "ix_best_of_series_lien_public",
                table: "best_of_series");

            migrationBuilder.DropColumn(
                name: "puuid_client",
                table: "players");

            migrationBuilder.DropColumn(
                name: "lien_public",
                table: "custom_games");

            migrationBuilder.DropColumn(
                name: "lien_public",
                table: "best_of_series");
        }
    }
}
