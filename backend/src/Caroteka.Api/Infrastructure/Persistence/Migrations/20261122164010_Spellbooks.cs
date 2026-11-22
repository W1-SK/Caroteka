using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Spellbooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "spellbooks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    character_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_spellbooks", x => x.id);
                    table.CheckConstraint("ck_spellbooks_title", "btrim(title) <> ''");
                    table.ForeignKey(
                        name: "fk_spellbooks_characters_character_id",
                        column: x => x.character_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_spellbooks_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "spellbook_spells",
                columns: table => new
                {
                    spellbook_id = table.Column<Guid>(type: "uuid", nullable: false),
                    spell_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_spellbook_spells", x => new { x.spellbook_id, x.spell_id });
                    table.CheckConstraint("ck_spellbook_spells_position", "position >= 0");
                    table.ForeignKey(
                        name: "fk_spellbook_spells_spellbooks_spellbook_id",
                        column: x => x.spellbook_id,
                        principalTable: "spellbooks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_spellbook_spells_spells_spell_id",
                        column: x => x.spell_id,
                        principalTable: "spells",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Deferred to commit so that reordering a book can swap positions within one transaction.
            migrationBuilder.Sql(
                "ALTER TABLE spellbook_spells ADD CONSTRAINT uq_spellbook_spells_position " +
                "UNIQUE (spellbook_id, position) DEFERRABLE INITIALLY DEFERRED;");

            migrationBuilder.CreateIndex(
                name: "ix_spellbook_spells_spell_id",
                table: "spellbook_spells",
                column: "spell_id");

            migrationBuilder.CreateIndex(
                name: "ix_spellbooks_character_id",
                table: "spellbooks",
                column: "character_id",
                filter: "character_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_spellbooks_owner_user_id",
                table: "spellbooks",
                column: "owner_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "spellbook_spells");

            migrationBuilder.DropTable(
                name: "spellbooks");
        }
    }
}
