using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhotosDiscordDesVotantsEtPronostiqueurs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "pronostiqueur_avatar_url",
                table: "pronostics",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "votant_avatar_url",
                table: "bulletins_de_vote",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "pronostiqueur_avatar_url",
                table: "pronostics");

            migrationBuilder.DropColumn(
                name: "votant_avatar_url",
                table: "bulletins_de_vote");
        }
    }
}
