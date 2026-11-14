using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompendiumDescriptionMarkdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "spells",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "races",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "monsters",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "feats",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "conditions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "classes",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "books",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "backgrounds",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description_md",
                table: "adventures",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "description_md",
                table: "spells");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "races");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "monsters");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "items");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "feats");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "conditions");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "classes");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "books");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "backgrounds");

            migrationBuilder.DropColumn(
                name: "description_md",
                table: "adventures");
        }
    }
}
