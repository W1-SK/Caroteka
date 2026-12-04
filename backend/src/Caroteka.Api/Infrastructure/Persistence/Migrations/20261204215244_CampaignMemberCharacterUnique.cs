using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CampaignMemberCharacterUnique : Migration
    {
        // Concurrent joins could link one character from several member rows. Keep the row in the campaign the
        // character itself points to, otherwise the earliest join, and unlink the rest so the unique index can be built.
        private const string UnlinkDuplicateCharacterAssignments =
            """
            UPDATE campaign_members AS m
            SET character_id = NULL
            FROM (
                SELECT member.id,
                       row_number() OVER (
                           PARTITION BY member.character_id
                           ORDER BY COALESCE(character.campaign_id = member.campaign_id, false) DESC,
                                    member.joined_at,
                                    member.id) AS position
                FROM campaign_members AS member
                JOIN characters AS character ON character.id = member.character_id
            ) AS ranked
            WHERE m.id = ranked.id AND ranked.position > 1;
            """;

        // The xmin concurrency tokens added to the model in this migration are PostgreSQL system columns, so there is
        // nothing to create or drop for them.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(UnlinkDuplicateCharacterAssignments);

            migrationBuilder.DropIndex(
                name: "ix_campaign_members_character_id",
                table: "campaign_members");

            migrationBuilder.CreateIndex(
                name: "ux_campaign_members_character_id",
                table: "campaign_members",
                column: "character_id",
                unique: true,
                filter: "character_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_campaign_members_character_id",
                table: "campaign_members");

            migrationBuilder.CreateIndex(
                name: "ix_campaign_members_character_id",
                table: "campaign_members",
                column: "character_id",
                filter: "character_id IS NOT NULL");
        }
    }
}
