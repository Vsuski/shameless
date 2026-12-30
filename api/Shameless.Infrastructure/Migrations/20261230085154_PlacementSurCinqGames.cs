using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlacementSurCinqGames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "placement_ancienne_regle",
                table: "players",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Le placement déjà fini (cinq games dans un mois, dont une notée) l'a été à ±1 : ces Joueurs gardent leur
            // cost et cette règle, même si une ancienne game est corrigée.
            migrationBuilder.Sql("UPDATE players SET placement_ancienne_regle = NOT is_placement;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "placement_ancienne_regle",
                table: "players");
        }
    }
}
