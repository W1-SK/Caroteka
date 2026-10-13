using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompendiumSearchIndex : Migration
    {
        // A plain view instead of a materialized one: it never goes stale and filters on name are pushed down into
        // every branch, where the per-table trigram and (key, language) indexes do the work. Altering a column
        // used here requires dropping and recreating the view in the same migration.
        private const string CreateView = """
            CREATE VIEW compendium_search_index AS
            SELECT id, 'spells'::text AS category, key, language, name, original_name, source, is_srd, owner_user_id,
                school::text AS badge
            FROM spells
            UNION ALL
            SELECT id, 'monsters', key, language, name, original_name, source, is_srd, owner_user_id,
                CASE WHEN challenge_rating IS NULL THEN NULL ELSE 'CR ' || challenge_rating_display END
            FROM monsters
            UNION ALL
            SELECT id, 'items', key, language, name, original_name, source, is_srd, owner_user_id, rarity::text
            FROM items
            UNION ALL
            SELECT id, 'classes', key, language, name, original_name, source, is_srd, owner_user_id, hit_die::text
            FROM classes
            UNION ALL
            SELECT id, 'races', key, language, name, original_name, source, is_srd, owner_user_id, size::text
            FROM races
            UNION ALL
            SELECT id, 'backgrounds', key, language, name, original_name, source, is_srd, owner_user_id, NULL::text
            FROM backgrounds
            UNION ALL
            SELECT id, 'feats', key, language, name, original_name, source, is_srd, owner_user_id, category::text
            FROM feats
            UNION ALL
            SELECT id, 'conditions', key, language, name, original_name, source, is_srd, owner_user_id, condition_type::text
            FROM conditions
            UNION ALL
            SELECT id, 'books', key, language, name, original_name, source, is_srd, owner_user_id, book_group::text
            FROM books
            UNION ALL
            SELECT id, 'adventures', key, language, name, original_name, source, is_srd, owner_user_id, storyline::text
            FROM adventures;
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(CreateView);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP VIEW compendium_search_index;");
        }
    }
}
