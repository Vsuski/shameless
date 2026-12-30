using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChangementsDeTierDuBot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_evenements_bot_type_game_id",
                table: "evenements_bot");

            migrationBuilder.AddColumn<decimal>(
                name: "ancien_cost",
                table: "evenements_bot",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "nouveau_cost",
                table: "evenements_bot",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "player_id",
                table: "evenements_bot",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_evenements_bot_player_id",
                table: "evenements_bot",
                column: "player_id");

            migrationBuilder.CreateIndex(
                name: "ix_evenements_bot_type_game_id",
                table: "evenements_bot",
                columns: new[] { "type", "game_id" },
                unique: true,
                filter: "game_id IS NOT NULL AND player_id IS NULL");

            migrationBuilder.AddForeignKey(
                name: "fk_evenements_bot_players_player_id",
                table: "evenements_bot",
                column: "player_id",
                principalTable: "players",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La version d'avant ne connaît pas ce type, et une Game peut en avoir plusieurs.
            migrationBuilder.Sql("DELETE FROM evenements_bot WHERE type = 'cost_tier_changed';");

            migrationBuilder.DropForeignKey(
                name: "fk_evenements_bot_players_player_id",
                table: "evenements_bot");

            migrationBuilder.DropIndex(
                name: "ix_evenements_bot_player_id",
                table: "evenements_bot");

            migrationBuilder.DropIndex(
                name: "ix_evenements_bot_type_game_id",
                table: "evenements_bot");

            migrationBuilder.DropColumn(
                name: "ancien_cost",
                table: "evenements_bot");

            migrationBuilder.DropColumn(
                name: "nouveau_cost",
                table: "evenements_bot");

            migrationBuilder.DropColumn(
                name: "player_id",
                table: "evenements_bot");

            migrationBuilder.CreateIndex(
                name: "ix_evenements_bot_type_game_id",
                table: "evenements_bot",
                columns: new[] { "type", "game_id" },
                unique: true,
                filter: "game_id IS NOT NULL");
        }
    }
}
