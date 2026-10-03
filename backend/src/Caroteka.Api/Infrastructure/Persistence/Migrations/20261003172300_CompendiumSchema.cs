using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompendiumSchema : Migration
    {
        private static readonly string[] SearchableTables =
        [
            "adventures", "backgrounds", "books", "classes", "conditions",
            "feats", "items", "monsters", "races", "spells",
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Both extensions are trusted since PostgreSQL 13, so the database owner can create them.
            // Everything is schema-qualified so pg_restore and a changed search_path cannot break the index expressions.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent WITH SCHEMA public;");
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA public;");

            // unaccent() is only STABLE (its dictionary can change), so it cannot be used in an index directly.
            migrationBuilder.Sql("""
                CREATE FUNCTION public.immutable_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            migrationBuilder.CreateTable(
                name: "adventures",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    storyline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    min_level = table.Column<int>(type: "integer", nullable: true),
                    max_level = table.Column<int>(type: "integer", nullable: true),
                    published = table.Column<DateOnly>(type: "date", nullable: true),
                    author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_adventures", x => x.id);
                    table.CheckConstraint("ck_adventures_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_adventures_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_adventures_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_adventures_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_adventures_level_order", "min_level <= max_level");
                    table.CheckConstraint("ck_adventures_max_level", "max_level BETWEEN 1 AND 20");
                    table.CheckConstraint("ck_adventures_min_level", "min_level BETWEEN 1 AND 20");
                    table.CheckConstraint("ck_adventures_page", "page > 0");
                    table.CheckConstraint("ck_adventures_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "backgrounds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    skill_proficiencies = table.Column<string>(type: "text", nullable: true),
                    tool_proficiencies = table.Column<string>(type: "text", nullable: true),
                    languages = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_backgrounds", x => x.id);
                    table.CheckConstraint("ck_backgrounds_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_backgrounds_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_backgrounds_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_backgrounds_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_backgrounds_page", "page > 0");
                    table.CheckConstraint("ck_backgrounds_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "books",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    book_group = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    published = table.Column<DateOnly>(type: "date", nullable: true),
                    author = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_books", x => x.id);
                    table.CheckConstraint("ck_books_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_books_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_books_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_books_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_books_page", "page > 0");
                    table.CheckConstraint("ck_books_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "classes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    hit_die = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    primary_ability = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    saving_throws = table.Column<string[]>(type: "text[]", nullable: false),
                    saving_throws_display = table.Column<string>(type: "text", nullable: false),
                    spellcasting_ability = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_classes", x => x.id);
                    table.CheckConstraint("ck_classes_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_classes_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_classes_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_classes_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_classes_page", "page > 0");
                    table.CheckConstraint("ck_classes_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "conditions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    condition_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conditions", x => x.id);
                    table.CheckConstraint("ck_conditions_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_conditions_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_conditions_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_conditions_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_conditions_page", "page > 0");
                    table.CheckConstraint("ck_conditions_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "feats",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    prerequisite = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feats", x => x.id);
                    table.CheckConstraint("ck_feats_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_feats_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_feats_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_feats_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_feats_page", "page > 0");
                    table.CheckConstraint("ck_feats_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    item_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    rarity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    requires_attunement = table.Column<bool>(type: "boolean", nullable: false),
                    attunement_requirement = table.Column<string>(type: "text", nullable: true),
                    weight = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    value_in_copper = table.Column<long>(type: "bigint", nullable: true),
                    damage = table.Column<string>(type: "text", nullable: true),
                    properties = table.Column<string[]>(type: "text[]", nullable: false),
                    properties_display = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_items", x => x.id);
                    table.CheckConstraint("ck_items_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_items_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_items_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_items_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_items_page", "page > 0");
                    table.CheckConstraint("ck_items_srd_origin", "is_srd = (content_origin = 'Srd')");
                    table.CheckConstraint("ck_items_value_in_copper", "value_in_copper >= 0");
                    table.CheckConstraint("ck_items_weight", "weight >= 0");
                });

            migrationBuilder.CreateTable(
                name: "monsters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    size = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    alignment = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    armor_class = table.Column<int>(type: "integer", nullable: false),
                    hit_points = table.Column<int>(type: "integer", nullable: false),
                    hit_points_formula = table.Column<string>(type: "text", nullable: false),
                    speed = table.Column<string>(type: "text", nullable: false),
                    challenge_rating = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false),
                    challenge_rating_display = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    strength = table.Column<int>(type: "integer", nullable: false),
                    dexterity = table.Column<int>(type: "integer", nullable: false),
                    constitution = table.Column<int>(type: "integer", nullable: false),
                    intelligence = table.Column<int>(type: "integer", nullable: false),
                    wisdom = table.Column<int>(type: "integer", nullable: false),
                    charisma = table.Column<int>(type: "integer", nullable: false),
                    senses = table.Column<string>(type: "text", nullable: true),
                    languages = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_monsters", x => x.id);
                    table.CheckConstraint("ck_monsters_challenge_rating", "challenge_rating BETWEEN 0 AND 30");
                    table.CheckConstraint("ck_monsters_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_monsters_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_monsters_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_monsters_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_monsters_page", "page > 0");
                    table.CheckConstraint("ck_monsters_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "races",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    size = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    speed = table.Column<string>(type: "text", nullable: false),
                    ability_bonuses = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_races", x => x.id);
                    table.CheckConstraint("ck_races_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_races_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_races_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_races_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_races_page", "page > 0");
                    table.CheckConstraint("ck_races_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateTable(
                name: "spells",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    original_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    source = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    page = table.Column<int>(type: "integer", nullable: true),
                    is_srd = table.Column<bool>(type: "boolean", nullable: false),
                    content_origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_json = table.Column<string>(type: "jsonb", nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    school = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    casting_time = table.Column<string>(type: "text", nullable: false),
                    range = table.Column<string>(type: "text", nullable: false),
                    components = table.Column<string>(type: "text", nullable: false),
                    duration = table.Column<string>(type: "text", nullable: false),
                    is_ritual = table.Column<bool>(type: "boolean", nullable: false),
                    requires_concentration = table.Column<bool>(type: "boolean", nullable: false),
                    classes = table.Column<string[]>(type: "text[]", nullable: false),
                    classes_display = table.Column<string>(type: "text", nullable: true),
                    damage_types = table.Column<string[]>(type: "text[]", nullable: false),
                    damage_types_display = table.Column<string>(type: "text", nullable: true),
                    saving_throws = table.Column<string[]>(type: "text[]", nullable: false),
                    saving_throw_display = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_spells", x => x.id);
                    table.CheckConstraint("ck_spells_content_origin", "content_origin IN ('Srd', 'Full', 'Homebrew')");
                    table.CheckConstraint("ck_spells_homebrew_key", "(owner_user_id IS NULL AND key NOT LIKE '%|hb:%') OR (owner_user_id IS NOT NULL AND key LIKE ('%|hb:' || owner_user_id::text))");
                    table.CheckConstraint("ck_spells_homebrew_owner", "(content_origin = 'Homebrew') = (owner_user_id IS NOT NULL)");
                    table.CheckConstraint("ck_spells_language", "language IN ('cs', 'en')");
                    table.CheckConstraint("ck_spells_level", "level BETWEEN 0 AND 9");
                    table.CheckConstraint("ck_spells_page", "page > 0");
                    table.CheckConstraint("ck_spells_srd_origin", "is_srd = (content_origin = 'Srd')");
                });

            migrationBuilder.CreateIndex(
                name: "ix_adventures_key_language",
                table: "adventures",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_adventures_language_is_srd_name",
                table: "adventures",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_adventures_language_min_level_max_level",
                table: "adventures",
                columns: new[] { "language", "min_level", "max_level" });

            migrationBuilder.CreateIndex(
                name: "ix_adventures_owner_user_id",
                table: "adventures",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_backgrounds_key_language",
                table: "backgrounds",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_backgrounds_language_is_srd_name",
                table: "backgrounds",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_backgrounds_owner_user_id",
                table: "backgrounds",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_books_key_language",
                table: "books",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_books_language_book_group",
                table: "books",
                columns: new[] { "language", "book_group" });

            migrationBuilder.CreateIndex(
                name: "ix_books_language_is_srd_name",
                table: "books",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_books_owner_user_id",
                table: "books",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_classes_key_language",
                table: "classes",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_classes_language_hit_die",
                table: "classes",
                columns: new[] { "language", "hit_die" });

            migrationBuilder.CreateIndex(
                name: "ix_classes_language_is_srd_name",
                table: "classes",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_classes_owner_user_id",
                table: "classes",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_classes_saving_throws",
                table: "classes",
                column: "saving_throws")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_conditions_key_language",
                table: "conditions",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conditions_language_condition_type",
                table: "conditions",
                columns: new[] { "language", "condition_type" });

            migrationBuilder.CreateIndex(
                name: "ix_conditions_language_is_srd_name",
                table: "conditions",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_conditions_owner_user_id",
                table: "conditions",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_feats_key_language",
                table: "feats",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_feats_language_category",
                table: "feats",
                columns: new[] { "language", "category" });

            migrationBuilder.CreateIndex(
                name: "ix_feats_language_is_srd_name",
                table: "feats",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_feats_owner_user_id",
                table: "feats",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_items_key_language",
                table: "items",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_items_language_is_srd_name",
                table: "items",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_items_language_item_type",
                table: "items",
                columns: new[] { "language", "item_type" });

            migrationBuilder.CreateIndex(
                name: "ix_items_language_rarity",
                table: "items",
                columns: new[] { "language", "rarity" });

            migrationBuilder.CreateIndex(
                name: "ix_items_owner_user_id",
                table: "items",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_items_properties",
                table: "items",
                column: "properties")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_monsters_key_language",
                table: "monsters",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_challenge_rating",
                table: "monsters",
                columns: new[] { "language", "challenge_rating" });

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_is_srd_name",
                table: "monsters",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_monsters_language_type",
                table: "monsters",
                columns: new[] { "language", "type" });

            migrationBuilder.CreateIndex(
                name: "ix_monsters_owner_user_id",
                table: "monsters",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_races_key_language",
                table: "races",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_races_language_is_srd_name",
                table: "races",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_races_language_size",
                table: "races",
                columns: new[] { "language", "size" });

            migrationBuilder.CreateIndex(
                name: "ix_races_owner_user_id",
                table: "races",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_spells_classes",
                table: "spells",
                column: "classes")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_spells_damage_types",
                table: "spells",
                column: "damage_types")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_spells_key_language",
                table: "spells",
                columns: new[] { "key", "language" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_spells_language_is_srd_name",
                table: "spells",
                columns: new[] { "language", "is_srd", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_spells_language_level",
                table: "spells",
                columns: new[] { "language", "level" });

            migrationBuilder.CreateIndex(
                name: "ix_spells_language_school",
                table: "spells",
                columns: new[] { "language", "school" });

            migrationBuilder.CreateIndex(
                name: "ix_spells_owner_user_id",
                table: "spells",
                column: "owner_user_id",
                filter: "owner_user_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_spells_saving_throws",
                table: "spells",
                column: "saving_throws")
                .Annotation("Npgsql:IndexMethod", "gin");

            // Unaccenting first leaves only ASCII for lower(), so case folding does not depend on the collation.
            foreach (var table in SearchableTables)
            {
                migrationBuilder.Sql($"CREATE INDEX ix_{table}_name_trgm ON {table} USING gin (lower(public.immutable_unaccent(name)) public.gin_trgm_ops);");
                migrationBuilder.Sql($"CREATE INDEX ix_{table}_original_name_trgm ON {table} USING gin (lower(public.immutable_unaccent(original_name)) public.gin_trgm_ops);");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "adventures");

            migrationBuilder.DropTable(
                name: "backgrounds");

            migrationBuilder.DropTable(
                name: "books");

            migrationBuilder.DropTable(
                name: "classes");

            migrationBuilder.DropTable(
                name: "conditions");

            migrationBuilder.DropTable(
                name: "feats");

            migrationBuilder.DropTable(
                name: "items");

            migrationBuilder.DropTable(
                name: "monsters");

            migrationBuilder.DropTable(
                name: "races");

            migrationBuilder.DropTable(
                name: "spells");

            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.immutable_unaccent(text);");
            migrationBuilder.Sql("DROP EXTENSION IF EXISTS pg_trgm;");
            migrationBuilder.Sql("DROP EXTENSION IF EXISTS unaccent;");
        }
    }
}
