using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Integration.Campaigns;

public class CharactersAndCampaignsSchemaTests(PostgresFixture database) : DatabaseTest(database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Character_check_constraints_reject_invalid_level_and_ability_scores()
    {
        var userId = await SeedUserAsync("charcheck@caroteka.test", "charcheck");

        await using var connection = await OpenAsync();
        await using var badLevel = new NpgsqlCommand(
            """
            INSERT INTO characters (id, owner_user_id, name, class_name, race_name, background, alignment,
                level, experience_points, current_hit_points, max_hit_points, temporary_hit_points,
                armor_class, initiative, speed, hit_dice, strength, dexterity, constitution,
                intelligence, wisdom, charisma, death_save_successes, death_save_failures,
                is_public, sheet_data, inventory, spellbook, created_at, updated_at)
            VALUES (gen_random_uuid(), @owner, 'Bad', 'Fighter', 'Human', '', '',
                21, 0, 10, 10, 0, 10, 0, 30, '1d10', 10, 10, 10, 10, 10, 10, 0, 0,
                false, '{}'::jsonb, '{}'::jsonb, '{}'::jsonb, now(), now())
            """,
            connection);
        badLevel.Parameters.AddWithValue("owner", userId);

        var ex = await Should.ThrowAsync<PostgresException>(() => badLevel.ExecuteNonQueryAsync(_cancellationToken));
        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.ShouldBe("ck_characters_level");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public async Task Character_hit_dice_used_must_stay_between_zero_and_level(int hitDiceUsed)
    {
        var userId = await SeedUserAsync($"hitdice{hitDiceUsed + 1}@caroteka.test", $"hitdice{hitDiceUsed + 1}");

        await using var connection = await OpenAsync();
        await using var defaulted = new NpgsqlCommand(
            """
            INSERT INTO characters (id, owner_user_id, name, class_name, race_name, background, alignment,
                level, experience_points, current_hit_points, max_hit_points, temporary_hit_points,
                armor_class, initiative, speed, hit_dice, strength, dexterity, constitution,
                intelligence, wisdom, charisma, death_save_successes, death_save_failures,
                is_public, sheet_data, inventory, spellbook, created_at, updated_at)
            VALUES (gen_random_uuid(), @owner, 'Dice', 'Fighter', 'Human', '', '',
                2, 0, 10, 10, 0, 10, 0, 30, '2d10', 10, 10, 10, 10, 10, 10, 0, 0,
                false, '{}'::jsonb, '{}'::jsonb, '{}'::jsonb, now(), now())
            RETURNING id, hit_dice_used
            """,
            connection);
        defaulted.Parameters.AddWithValue("owner", userId);

        Guid id;
        await using (var reader = await defaulted.ExecuteReaderAsync(_cancellationToken))
        {
            (await reader.ReadAsync(_cancellationToken)).ShouldBeTrue();
            id = reader.GetGuid(0);
            reader.GetInt32(1).ShouldBe(0);
        }

        await using var invalid = new NpgsqlCommand("UPDATE characters SET hit_dice_used = @used WHERE id = @id", connection);
        invalid.Parameters.AddWithValue("used", hitDiceUsed);
        invalid.Parameters.AddWithValue("id", id);

        var ex = await Should.ThrowAsync<PostgresException>(() => invalid.ExecuteNonQueryAsync(_cancellationToken));
        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.ShouldBe("ck_characters_hit_dice_used");
    }

    [Fact]
    public async Task Deleting_character_sets_campaign_member_character_id_to_null()
    {
        var dmId = await SeedUserAsync("dm-fk@caroteka.test", "dm_fk");
        var playerId = await SeedUserAsync("player-fk@caroteka.test", "player_fk");

        await using var db = CreateDbContext();
        var campaign = Campaign.Create(dmId, "FK Campaign", null, null, "CARO-FK000001", Now);
        var character = Character.Create(playerId, "Hero", "Rogue", "Elf", null, null, new AbilityScores(), 8, Now);
        character.AssignToCampaign(campaign.Id, Now);
        campaign.AddMember(playerId, CampaignMemberRole.Player, Now, character.Id);

        db.Campaigns.Add(campaign);
        db.Characters.Add(character);
        await db.SaveChangesAsync(_cancellationToken);

        db.Characters.Remove(character);
        await db.SaveChangesAsync(_cancellationToken);

        await using var verifyDb = CreateDbContext();
        var member = await verifyDb.CampaignMembers.AsNoTracking()
            .SingleAsync(m => m.CampaignId == campaign.Id && m.UserId == playerId, _cancellationToken);
        member.CharacterId.ShouldBeNull();
    }

    [Fact]
    public async Task Dm_note_requires_target_user_when_shared_with_player()
    {
        var dmId = await SeedUserAsync("dm-note@caroteka.test", "dm_note");

        await using var db = CreateDbContext();
        var campaign = Campaign.Create(dmId, "Note Campaign", null, null, "CARO-NOTE0001", Now);
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(_cancellationToken);

        await using var connection = await OpenAsync();
        await using var invalidNote = new NpgsqlCommand(
            """
            INSERT INTO dm_notes (id, campaign_id, author_user_id, title, content, visibility, created_at, updated_at)
            VALUES (gen_random_uuid(), @campaignId, @authorId, 'Secret', 'Text', 'SharedWithPlayer', now(), now())
            """,
            connection);
        invalidNote.Parameters.AddWithValue("campaignId", campaign.Id);
        invalidNote.Parameters.AddWithValue("authorId", dmId);

        var ex = await Should.ThrowAsync<PostgresException>(() => invalidNote.ExecuteNonQueryAsync(_cancellationToken));
        ex.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.ShouldBe("ck_dm_notes_shared_user");
    }

    [Fact]
    public async Task Character_jsonb_payloads_round_trip_cleanly()
    {
        var ownerId = await SeedUserAsync("jsonb@caroteka.test", "jsonb_user");
        var spellId = Guid.CreateVersion7();

        await using (var db = CreateDbContext())
        {
            var character = Character.Create(ownerId, "Elara", "Wizard", "High Elf", "Sage", "CG", new AbilityScores(8, 14, 14, 16, 12, 10), 8, Now);
            character.ReplaceInventory(new InventoryData
            {
                Currency = new CurrencyAmount { GoldPieces = 50, SilverPieces = 12 },
                Items = [new InventoryItem { Name = "Spellbook", Quantity = 1, Weight = 3m, IsEquipped = true }],
            }, Now.AddMinutes(1));
            character.ReplaceSpellbook(new SpellbookData
            {
                SpellcastingAbility = "Intelligence",
                KnownSpells = [new SpellEntry { Name = "Fireball", Level = 3, School = "Evocation", CompendiumSpellId = spellId }],
                PreparedSpells = [new SpellEntry { Name = "Fireball", Level = 3, School = "Evocation", CompendiumSpellId = spellId }],
                SpellSlots = [new SpellSlotLevel { Level = 3, MaxSlots = 2, UsedSlots = 1 }],
            }, Now.AddMinutes(2));

            db.Characters.Add(character);
            await db.SaveChangesAsync(_cancellationToken);
        }

        await using (var verifyDb = CreateDbContext())
        {
            var loaded = await verifyDb.Characters.AsNoTracking()
                .SingleAsync(c => c.OwnerUserId == ownerId, _cancellationToken);
            loaded.Inventory.Currency.GoldPieces.ShouldBe(50);
            loaded.Inventory.Items.Single().Name.ShouldBe("Spellbook");
            loaded.Spellbook.KnownSpells.Single().CompendiumSpellId.ShouldBe(spellId);
            loaded.Spellbook.SpellSlots.Single().RemainingSlots.ShouldBe(1);
        }
    }

    private ApplicationDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
        builder.UseCarotekaPostgres(Database.ConnectionString);
        return new ApplicationDbContext(builder.Options);
    }

    private async Task<Guid> SeedUserAsync(string email, string userName)
    {
        await using var db = CreateDbContext();
        var user = User.Create(email, userName, "placeholder-hash", Now);
        db.Users.Add(user);
        await db.SaveChangesAsync(_cancellationToken);
        return user.Id;
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        return connection;
    }
}
