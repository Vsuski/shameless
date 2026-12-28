using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PlacementDesJoueurs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Même règle que PlayerMonthlyCost.AEvolue : un mois à cinq games, dont une notée, finit le placement.
            migrationBuilder.Sql("""
                UPDATE players p SET is_placement = NOT EXISTS (
                    SELECT 1 FROM player_monthly_costs m
                    WHERE m.player_id = p.id AND m.games_played >= 5 AND m.note_moyenne IS NOT NULL);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
