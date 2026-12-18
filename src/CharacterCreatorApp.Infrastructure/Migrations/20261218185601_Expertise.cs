using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CharacterCreatorApp.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Expertise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExpertiseCount",
                table: "Feats",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ExpertiseGrants",
                table: "Classes",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "ExpertiseIds",
                table: "Characters",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "ExpertisePicks",
                table: "CharacterDrafts",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExpertiseCount",
                table: "Feats");

            migrationBuilder.DropColumn(
                name: "ExpertiseGrants",
                table: "Classes");

            migrationBuilder.DropColumn(
                name: "ExpertiseIds",
                table: "Characters");

            migrationBuilder.DropColumn(
                name: "ExpertisePicks",
                table: "CharacterDrafts");
        }
    }
}
