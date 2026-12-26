using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class GamesDeTest : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "games_de_test",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    player_id = table.Column<int>(type: "integer", nullable: false),
                    code_companion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    lancee_le = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    abandonnee_le = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    recue_le = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    riot_match_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    rapport = table.Column<string>(type: "json", nullable: true),
                    replay = table.Column<string>(type: "json", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_games_de_test", x => x.id);
                    table.ForeignKey(
                        name: "fk_games_de_test_players_player_id",
                        column: x => x.player_id,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_games_de_test_code_companion",
                table: "games_de_test",
                column: "code_companion",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_games_de_test_player_id",
                table: "games_de_test",
                column: "player_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "games_de_test");
        }
    }
}
