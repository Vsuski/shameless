using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <summary>
    /// Tous les Joueurs non retirés passent à la règle de l'ADR 0034, Peak compris, même ceux au placement déjà fini. La
    /// migration les remet en placement et libère leur cost de départ ; <c>RecalculDesPlacements</c> fait le calcul au
    /// démarrage de l'API, puis ressort du placement ceux qui l'ont fini.
    /// </summary>
    public partial class RecalculDesJoueursPlaces : Migration
    {
        // Sans game comptée dans l'historique, le cost de départ n'est plus figé. Les mois repris de l'ancienne application
        // (sans cost de départ) ne sont pas recalculés : ils gardent leur compte.
        public const string Requete = """
            UPDATE player_monthly_costs m SET games_played = 0
            FROM players p
            WHERE p.id = m.player_id AND p.retire_le IS NULL AND m.cost_de_depart IS NOT NULL;

            UPDATE players SET placement_ancienne_regle = false, is_placement = true
            WHERE retire_le IS NULL;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(Requete);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rien à défaire dans le schéma ; les anciens costs ne se retrouvent que dans une sauvegarde.
        }
    }
}
