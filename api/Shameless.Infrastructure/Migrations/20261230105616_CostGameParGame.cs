using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <summary>
    /// Le cost game par game (ADR 0035). La migration sauvegarde les costs d'avant et marque tous les Joueurs ;
    /// <c>RejeuDesCosts</c> rejoue leurs Games au démarrage de l'API, avec le calcul C#.
    /// </summary>
    public partial class CostGameParGame : Migration
    {
        // Le cost actuel (sans mois) et chaque mois de tous les Joueurs. Hors du modèle EF : l'API ne la lit jamais.
        public const string Sauvegarde = """
            CREATE TABLE sauvegarde_costs_mensuels AS
            SELECT p.id AS player_id, NULL::date AS month, p.current_cost AS cost, p.is_placement,
                   NULL::numeric(3,1) AS cost_de_depart, NULL::varchar(20) AS source_du_cost_de_depart,
                   NULL::numeric(4,1) AS note_moyenne, NULL::integer AS base_mmr, NULL::integer AS winrate_adjustment,
                   NULL::integer AS games_played, NULL::integer AS wins, now() AS sauvegarde_le
            FROM players p
            UNION ALL
            SELECT m.player_id, m.month, m.final_cost, NULL, m.cost_de_depart, m.source_du_cost_de_depart,
                   m.note_moyenne, m.base_mmr, m.winrate_adjustment, m.games_played, m.wins, now()
            FROM player_monthly_costs m;
            """;

        /// <summary>Remet les costs sauvegardés. Un Joueur ajouté depuis garde les siens.</summary>
        public const string Restauration = """
            UPDATE players p SET current_cost = s.cost, is_placement = s.is_placement
            FROM sauvegarde_costs_mensuels s
            WHERE s.player_id = p.id AND s.month IS NULL;

            DELETE FROM player_monthly_costs m
            USING sauvegarde_costs_mensuels s
            WHERE s.player_id = m.player_id AND s.month IS NULL;

            INSERT INTO player_monthly_costs
                (player_id, month, final_cost, cost_de_depart, source_du_cost_de_depart, note_moyenne,
                 base_mmr, winrate_adjustment, games_played, wins)
            SELECT s.player_id, s.month, s.cost, s.cost_de_depart, s.source_du_cost_de_depart, s.note_moyenne,
                   s.base_mmr, s.winrate_adjustment, s.games_played, s.wins
            FROM sauvegarde_costs_mensuels s JOIN players p ON p.id = s.player_id
            WHERE s.month IS NOT NULL;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sauvegarde);

            migrationBuilder.AlterColumn<decimal>(
                name: "current_cost",
                table: "players",
                type: "numeric(4,2)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(3,1)",
                oldDefaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "cost_a_rejouer",
                table: "players",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "cost_de_depart",
                table: "players",
                type: "numeric(4,2)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "rang_de_depart_division",
                table: "players",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rang_de_depart_tier",
                table: "players",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "final_cost",
                table: "player_monthly_costs",
                type: "numeric(4,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(3,1)");

            migrationBuilder.AlterColumn<decimal>(
                name: "cost_de_depart",
                table: "player_monthly_costs",
                type: "numeric(4,2)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(3,1)",
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "gains_de_cost",
                columns: table => new
                {
                    player_id = table.Column<int>(type: "integer", nullable: false),
                    game_id = table.Column<int>(type: "integer", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    note = table.Column<int>(type: "integer", nullable: false),
                    cost_avant = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                    cost_apres = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                    gain_sans_bonus = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                    serie = table.Column<int>(type: "integer", nullable: false),
                    multiplicateur = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gains_de_cost", x => new { x.player_id, x.game_id });
                    table.ForeignKey(
                        name: "fk_gains_de_cost_custom_games_game_id",
                        column: x => x.game_id,
                        principalTable: "custom_games",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_gains_de_cost_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_gains_de_cost_game_id",
                table: "gains_de_cost",
                column: "game_id");

            migrationBuilder.Sql("UPDATE players SET cost_a_rejouer = true;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Restauration);
            migrationBuilder.DropTable(name: "sauvegarde_costs_mensuels");

            migrationBuilder.DropTable(
                name: "gains_de_cost");

            migrationBuilder.DropColumn(
                name: "cost_a_rejouer",
                table: "players");

            migrationBuilder.DropColumn(
                name: "cost_de_depart",
                table: "players");

            migrationBuilder.DropColumn(
                name: "rang_de_depart_division",
                table: "players");

            migrationBuilder.DropColumn(
                name: "rang_de_depart_tier",
                table: "players");

            migrationBuilder.AlterColumn<decimal>(
                name: "current_cost",
                table: "players",
                type: "numeric(3,1)",
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(4,2)",
                oldDefaultValue: 0m);

            migrationBuilder.AlterColumn<decimal>(
                name: "final_cost",
                table: "player_monthly_costs",
                type: "numeric(3,1)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(4,2)");

            migrationBuilder.AlterColumn<decimal>(
                name: "cost_de_depart",
                table: "player_monthly_costs",
                type: "numeric(3,1)",
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(4,2)",
                oldNullable: true);
        }
    }
}
