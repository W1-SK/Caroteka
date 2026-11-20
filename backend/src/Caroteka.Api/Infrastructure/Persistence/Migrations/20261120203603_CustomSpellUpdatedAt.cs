using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomSpellUpdatedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "spells",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "spells");
        }
    }
}
