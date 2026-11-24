using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomSpellUpdatedAtRequired : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE spells SET updated_at = now() WHERE owner_user_id IS NOT NULL AND updated_at IS NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_spells_homebrew_updated_at",
                table: "spells",
                sql: "owner_user_id IS NULL OR updated_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_spells_homebrew_updated_at",
                table: "spells");
        }
    }
}
