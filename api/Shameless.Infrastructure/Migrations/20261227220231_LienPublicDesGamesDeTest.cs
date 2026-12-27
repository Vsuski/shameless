using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LienPublicDesGamesDeTest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "lien_public",
                table: "games_de_test",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_games_de_test_lien_public",
                table: "games_de_test",
                column: "lien_public",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_games_de_test_lien_public",
                table: "games_de_test");

            migrationBuilder.DropColumn(
                name: "lien_public",
                table: "games_de_test");
        }
    }
}
