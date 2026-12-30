using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shameless.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ModeDeDraftDeLaSerie : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "mode_de_draft",
                table: "best_of_series",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Tournament"); // les Séries d'avant l'ADR 0032 avaient une draft
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "mode_de_draft",
                table: "best_of_series");
        }
    }
}
