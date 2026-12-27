using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <summary>
    /// Le nouveau barème du Rang SoloQ, division comprise (ADR 0012), pour les Joueurs dont le cost vient encore de leur
    /// rang : sans historique, ou dont le mois en cours est le seul et part du rang. Un cost fixé par un admin ou hérité
    /// d'un mois passé ne bouge pas.
    /// </summary>
    public partial class BaremeDuCostParDivision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TEMP TABLE bareme ON COMMIT DROP AS
                SELECT p.id AS player_id,
                       CASE upper(p.rank_tier)
                           WHEN 'BRONZE' THEN 1.1 + 0.1 * d.au_dessus
                           WHEN 'SILVER' THEN 1.5 + 0.1 * d.au_dessus
                           WHEN 'GOLD' THEN 2.0 + 0.1 * d.au_dessus
                           WHEN 'PLATINUM' THEN 2.5 + 0.1 * d.au_dessus
                           WHEN 'EMERALD' THEN 3.0 + 0.1 * d.au_dessus
                           WHEN 'DIAMOND' THEN 3.6 + 0.2 * d.au_dessus
                           WHEN 'MASTER' THEN 4.8
                           WHEN 'GRANDMASTER' THEN 5.5
                           WHEN 'CHALLENGER' THEN 6.0
                           ELSE 1.0
                       END AS cost
                FROM players p
                CROSS JOIN LATERAL (SELECT 4 - least(greatest(coalesce(p.rank_division, 4), 1), 4) AS au_dessus) d;

                -- Le mois en cours garde ce que ses games ont déjà fait gagner ou perdre.
                WITH corriges AS (
                    UPDATE player_monthly_costs m
                    SET final_cost = least(greatest(m.final_cost + b.cost - m.cost_de_depart, 1.0), 6.0),
                        cost_de_depart = b.cost
                    FROM bareme b
                    WHERE b.player_id = m.player_id
                      AND m.source_du_cost_de_depart = 'RangSoloQ'
                      AND m.month = date_trunc('month', now() AT TIME ZONE 'utc')
                      AND NOT EXISTS (SELECT 1 FROM player_monthly_costs a WHERE a.player_id = m.player_id AND a.id <> m.id)
                    RETURNING m.player_id, m.final_cost)
                UPDATE players p SET current_cost = c.final_cost FROM corriges c WHERE c.player_id = p.id;

                UPDATE players p SET current_cost = b.cost
                FROM bareme b
                WHERE b.player_id = p.id
                  AND NOT EXISTS (SELECT 1 FROM player_monthly_costs m WHERE m.player_id = p.id);

                DROP TABLE bareme;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rien à défaire dans le schéma : l'ancien barème ne se rétablit pas, les costs restent valables.
        }
    }
}
