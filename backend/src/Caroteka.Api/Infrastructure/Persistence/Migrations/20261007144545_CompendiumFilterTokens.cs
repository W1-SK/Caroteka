using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompendiumFilterTokens : Migration
    {
        private static readonly (string Table, string Column)[] TokenColumns =
        [
            ("spells", "school_token"),
            ("monsters", "size_token"),
            ("monsters", "type_token"),
            ("monsters", "alignment_token"),
            ("items", "item_type_token"),
            ("items", "rarity_token"),
            ("races", "size_token"),
            ("conditions", "condition_type_token"),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_spells_language_school",
                table: "spells");

            migrationBuilder.DropIndex(
                name: "ix_races_language_size",
                table: "races");

            migrationBuilder.DropIndex(
                name: "ix_monsters_language_type",
                table: "monsters");

            migrationBuilder.DropIndex(
                name: "ix_items_language_item_type",
                table: "items");

            migrationBuilder.DropIndex(
                name: "ix_items_language_rarity",
                table: "items");

            migrationBuilder.DropIndex(
                name: "ix_conditions_language_condition_type",
                table: "conditions");

            migrationBuilder.AddColumn<string>(
                name: "school_token",
                table: "spells",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "size_token",
                table: "races",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<decimal>(
                name: "challenge_rating",
                table: "monsters",
                type: "numeric(6,3)",
                precision: 6,
                scale: 3,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,3)",
                oldPrecision: 6,
                oldScale: 3);

            migrationBuilder.AddColumn<string>(
                name: "alignment_token",
                table: "monsters",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "size_token",
                table: "monsters",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "type_token",
                table: "monsters",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<decimal>(
                name: "weight",
                table: "items",
                type: "numeric(10,4)",
                precision: 10,
                scale: 4,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,3)",
                oldPrecision: 10,
                oldScale: 3,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "item_type_token",
                table: "items",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "rarity_token",
                table: "items",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "condition_type_token",
                table: "conditions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "ix_spells_language_school_token",
                table: "spells",
                columns: new[] { "language", "school_token" });

            // The empty default only exists so NOT NULL can be added; the model has no default, so drop it again.
            // Compendium tables are empty before the first import; if they are not, the token CHECKs below fail
            // loudly and the data has to be re-imported instead of carrying invalid tokens.
            foreach (var (table, column) in TokenColumns)
            {
                migrationBuilder.Sql($"ALTER TABLE {table} ALTER COLUMN {column} DROP DEFAULT;");
            }

            migrationBuilder.AddCheckConstraint(
                name: "ck_spells_school_token",
                table: "spells",
                sql: "school_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.CreateIndex(
                name: "ix_races_language_size_token",
                table: "races",
                columns: new[] { "language", "size_token" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_races_size_token",
                table: "races",
                sql: "size_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_size_token",
                table: "monsters",
                columns: new[] { "language", "size_token" });

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_type_token",
                table: "monsters",
                columns: new[] { "language", "type_token" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_monsters_alignment_token",
                table: "monsters",
                sql: "alignment_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_monsters_size_token",
                table: "monsters",
                sql: "size_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_monsters_type_token",
                table: "monsters",
                sql: "type_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.CreateIndex(
                name: "ix_items_language_item_type_token",
                table: "items",
                columns: new[] { "language", "item_type_token" });

            migrationBuilder.CreateIndex(
                name: "ix_items_language_rarity_token",
                table: "items",
                columns: new[] { "language", "rarity_token" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_items_item_type_token",
                table: "items",
                sql: "item_type_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_items_rarity_token",
                table: "items",
                sql: "rarity_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");

            migrationBuilder.CreateIndex(
                name: "ix_conditions_language_condition_type_token",
                table: "conditions",
                columns: new[] { "language", "condition_type_token" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_conditions_condition_type_token",
                table: "conditions",
                sql: "condition_type_token ~ '^[a-z0-9]+([ ''-][a-z0-9]+)*$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_spells_language_school_token",
                table: "spells");

            migrationBuilder.DropCheckConstraint(
                name: "ck_spells_school_token",
                table: "spells");

            migrationBuilder.DropIndex(
                name: "ix_races_language_size_token",
                table: "races");

            migrationBuilder.DropCheckConstraint(
                name: "ck_races_size_token",
                table: "races");

            migrationBuilder.DropIndex(
                name: "ix_monsters_language_size_token",
                table: "monsters");

            migrationBuilder.DropIndex(
                name: "ix_monsters_language_type_token",
                table: "monsters");

            migrationBuilder.DropCheckConstraint(
                name: "ck_monsters_alignment_token",
                table: "monsters");

            migrationBuilder.DropCheckConstraint(
                name: "ck_monsters_size_token",
                table: "monsters");

            migrationBuilder.DropCheckConstraint(
                name: "ck_monsters_type_token",
                table: "monsters");

            migrationBuilder.DropIndex(
                name: "ix_items_language_item_type_token",
                table: "items");

            migrationBuilder.DropIndex(
                name: "ix_items_language_rarity_token",
                table: "items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_items_item_type_token",
                table: "items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_items_rarity_token",
                table: "items");

            migrationBuilder.DropIndex(
                name: "ix_conditions_language_condition_type_token",
                table: "conditions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_conditions_condition_type_token",
                table: "conditions");

            migrationBuilder.DropColumn(
                name: "school_token",
                table: "spells");

            migrationBuilder.DropColumn(
                name: "size_token",
                table: "races");

            migrationBuilder.DropColumn(
                name: "alignment_token",
                table: "monsters");

            migrationBuilder.DropColumn(
                name: "size_token",
                table: "monsters");

            migrationBuilder.DropColumn(
                name: "type_token",
                table: "monsters");

            migrationBuilder.DropColumn(
                name: "item_type_token",
                table: "items");

            migrationBuilder.DropColumn(
                name: "rarity_token",
                table: "items");

            migrationBuilder.DropColumn(
                name: "condition_type_token",
                table: "conditions");

            migrationBuilder.AlterColumn<decimal>(
                name: "challenge_rating",
                table: "monsters",
                type: "numeric(6,3)",
                precision: 6,
                scale: 3,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,3)",
                oldPrecision: 6,
                oldScale: 3,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "weight",
                table: "items",
                type: "numeric(10,3)",
                precision: 10,
                scale: 3,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(10,4)",
                oldPrecision: 10,
                oldScale: 4,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_spells_language_school",
                table: "spells",
                columns: new[] { "language", "school" });

            migrationBuilder.CreateIndex(
                name: "ix_races_language_size",
                table: "races",
                columns: new[] { "language", "size" });

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_type",
                table: "monsters",
                columns: new[] { "language", "type" });

            migrationBuilder.CreateIndex(
                name: "ix_items_language_item_type",
                table: "items",
                columns: new[] { "language", "item_type" });

            migrationBuilder.CreateIndex(
                name: "ix_items_language_rarity",
                table: "items",
                columns: new[] { "language", "rarity" });

            migrationBuilder.CreateIndex(
                name: "ix_conditions_language_condition_type",
                table: "conditions",
                columns: new[] { "language", "condition_type" });
        }
    }
}
