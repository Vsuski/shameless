using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RolesEtSidesAvantLaDraft : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "role",
                table: "custom_game_participants",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "side_equipe_a_prochaine_game",
                table: "best_of_series",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "role",
                table: "custom_game_participants");

            migrationBuilder.DropColumn(
                name: "side_equipe_a_prochaine_game",
                table: "best_of_series");
        }
    }
}
