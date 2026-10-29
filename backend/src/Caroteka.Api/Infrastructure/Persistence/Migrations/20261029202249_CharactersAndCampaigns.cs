using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Caroteka.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CharactersAndCampaigns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "campaigns",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    dungeon_master_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    setting = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    invite_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    auto_currency_exchange = table.Column<bool>(type: "boolean", nullable: false),
                    encumbrance_rule = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_campaigns", x => x.id);
                    table.CheckConstraint("ck_campaigns_encumbrance_rule", "encumbrance_rule IN ('None', 'Standard', 'Variant')");
                    table.ForeignKey(
                        name: "fk_campaigns_users_dungeon_master_user_id",
                        column: x => x.dungeon_master_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "characters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    class_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    subclass = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    race_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    subrace_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    background = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    alignment = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    level = table.Column<int>(type: "integer", nullable: false),
                    experience_points = table.Column<int>(type: "integer", nullable: false),
                    current_hit_points = table.Column<int>(type: "integer", nullable: false),
                    max_hit_points = table.Column<int>(type: "integer", nullable: false),
                    temporary_hit_points = table.Column<int>(type: "integer", nullable: false),
                    armor_class = table.Column<int>(type: "integer", nullable: false),
                    initiative = table.Column<int>(type: "integer", nullable: false),
                    speed = table.Column<int>(type: "integer", nullable: false),
                    hit_dice = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    strength = table.Column<int>(type: "integer", nullable: false),
                    dexterity = table.Column<int>(type: "integer", nullable: false),
                    constitution = table.Column<int>(type: "integer", nullable: false),
                    intelligence = table.Column<int>(type: "integer", nullable: false),
                    wisdom = table.Column<int>(type: "integer", nullable: false),
                    charisma = table.Column<int>(type: "integer", nullable: false),
                    death_save_successes = table.Column<int>(type: "integer", nullable: false),
                    death_save_failures = table.Column<int>(type: "integer", nullable: false),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    sheet_data = table.Column<string>(type: "jsonb", nullable: false),
                    inventory = table.Column<string>(type: "jsonb", nullable: false),
                    spellbook = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_characters", x => x.id);
                    table.CheckConstraint("ck_characters_ability_scores", "strength BETWEEN 1 AND 30 AND dexterity BETWEEN 1 AND 30 AND constitution BETWEEN 1 AND 30 AND intelligence BETWEEN 1 AND 30 AND wisdom BETWEEN 1 AND 30 AND charisma BETWEEN 1 AND 30");
                    table.CheckConstraint("ck_characters_ac", "armor_class >= 0");
                    table.CheckConstraint("ck_characters_current_hp", "current_hit_points >= 0 AND current_hit_points <= max_hit_points");
                    table.CheckConstraint("ck_characters_death_saves", "death_save_successes BETWEEN 0 AND 3 AND death_save_failures BETWEEN 0 AND 3");
                    table.CheckConstraint("ck_characters_level", "level BETWEEN 1 AND 20");
                    table.CheckConstraint("ck_characters_max_hp", "max_hit_points > 0");
                    table.CheckConstraint("ck_characters_speed", "speed >= 0");
                    table.CheckConstraint("ck_characters_temp_hp", "temporary_hit_points >= 0");
                    table.CheckConstraint("ck_characters_xp", "experience_points >= 0");
                    table.ForeignKey(
                        name: "fk_characters_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_characters_users_owner_user_id",
                        column: x => x.owner_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "campaign_members",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    character_id = table.Column<Guid>(type: "uuid", nullable: true),
                    member_role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    joined_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    allows_dm_stat_edits = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_campaign_members", x => x.id);
                    table.CheckConstraint("ck_campaign_members_role", "member_role IN ('DungeonMaster', 'Player', 'Spectator')");
                    table.ForeignKey(
                        name: "fk_campaign_members_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_campaign_members_characters_character_id",
                        column: x => x.character_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_campaign_members_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "dm_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    visibility = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    related_character_id = table.Column<Guid>(type: "uuid", nullable: true),
                    related_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dm_notes", x => x.id);
                    table.CheckConstraint("ck_dm_notes_shared_user", "visibility <> 'SharedWithPlayer' OR related_user_id IS NOT NULL");
                    table.CheckConstraint("ck_dm_notes_visibility", "visibility IN ('DmOnly', 'SharedWithPlayer', 'Public')");
                    table.ForeignKey(
                        name: "fk_dm_notes_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalTable: "campaigns",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_dm_notes_characters_related_character_id",
                        column: x => x.related_character_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_dm_notes_users_author_user_id",
                        column: x => x.author_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_dm_notes_users_related_user_id",
                        column: x => x.related_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_campaign_members_campaign_id_user_id",
                table: "campaign_members",
                columns: new[] { "campaign_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_campaign_members_character_id",
                table: "campaign_members",
                column: "character_id",
                filter: "character_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_campaign_members_user_id",
                table: "campaign_members",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_campaigns_dungeon_master_user_id",
                table: "campaigns",
                column: "dungeon_master_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_campaigns_invite_code",
                table: "campaigns",
                column: "invite_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_characters_campaign_id",
                table: "characters",
                column: "campaign_id",
                filter: "campaign_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_characters_owner_user_id",
                table: "characters",
                column: "owner_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_dm_notes_author_user_id",
                table: "dm_notes",
                column: "author_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_dm_notes_campaign_id_created_at",
                table: "dm_notes",
                columns: new[] { "campaign_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_dm_notes_related_character_id",
                table: "dm_notes",
                column: "related_character_id");

            migrationBuilder.CreateIndex(
                name: "ix_dm_notes_related_user_id",
                table: "dm_notes",
                column: "related_user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "campaign_members");

            migrationBuilder.DropTable(
                name: "dm_notes");

            migrationBuilder.DropTable(
                name: "characters");

            migrationBuilder.DropTable(
                name: "campaigns");
        }
    }
}
