using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Campaigns;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Identity;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Caroteka.Tests.Integration.Campaigns;

public class CampaignMemberCharacterUniqueMigrationTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string PreviousMigration = "20261127161532_UserSecurityStamp";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Character_id_has_a_partial_unique_index()
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT indexname, indexdef FROM pg_indexes WHERE tablename = 'campaign_members' AND indexdef LIKE '%(character_id)%'",
            connection);

        var indexes = new List<(string Name, string Definition)>();
        await using (var reader = await command.ExecuteReaderAsync(_cancellationToken))
        {
            while (await reader.ReadAsync(_cancellationToken))
            {
                indexes.Add((reader.GetString(0), reader.GetString(1)));
            }
        }

        var index = indexes.ShouldHaveSingleItem();
        index.Name.ShouldBe("ux_campaign_members_character_id");
        index.Definition.ShouldStartWith("CREATE UNIQUE INDEX");
        index.Definition.ShouldEndWith("WHERE (character_id IS NOT NULL)");
    }

    [Fact]
    public async Task Migration_unlinks_duplicate_character_assignments_before_building_the_unique_index()
    {
        await using (var db = CreateDbContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(PreviousMigration, _cancellationToken);
        }

        try
        {
            var dm = await SeedUserAsync("dungeon_master");
            var first = await SeedUserAsync("first_player");
            var second = await SeedUserAsync("second_player");

            var amber = Campaign.Create(dm, "Amber", null, null, "CARO-AMBER001", Now);
            var basalt = Campaign.Create(dm, "Basalt", null, null, "CARO-BASALT1", Now);
            var cobalt = Campaign.Create(dm, "Cobalt", null, null, "CARO-COBALT1", Now);

            // Linked three times; the character points at Amber although Basalt was joined first.
            var pointed = Character.Create(first, "Pointed", "Rogue", "Elf", null, null, new AbilityScores(), 8, Now);
            pointed.AssignToCampaign(amber.Id, Now);
            var keptByPointer = amber.AddMember(first, CampaignMemberRole.Player, Now.AddMinutes(2), pointed.Id);
            var droppedEarlier = basalt.AddMember(first, CampaignMemberRole.Player, Now.AddMinutes(1), pointed.Id);
            var droppedLater = cobalt.AddMember(first, CampaignMemberRole.Player, Now.AddMinutes(3), pointed.Id);

            // Linked twice and points nowhere, so the earliest join wins.
            var unpointed = Character.Create(second, "Unpointed", "Wizard", "Gnome", null, null, new AbilityScores(), 6, Now);
            var droppedLatest = amber.AddMember(second, CampaignMemberRole.Player, Now.AddMinutes(5), unpointed.Id);
            var keptByJoinOrder = basalt.AddMember(second, CampaignMemberRole.Player, Now.AddMinutes(4), unpointed.Id);

            await using (var db = CreateDbContext())
            {
                db.Characters.AddRange(pointed, unpointed);
                db.Campaigns.AddRange(amber, basalt, cobalt);
                await db.SaveChangesAsync(_cancellationToken);
            }

            await using (var db = CreateDbContext())
            {
                await db.Database.MigrateAsync(_cancellationToken);

                var links = await db.CampaignMembers.AsNoTracking()
                    .Where(m => m.UserId == first || m.UserId == second)
                    .ToDictionaryAsync(m => m.Id, m => m.CharacterId, _cancellationToken);

                links[keptByPointer.Id].ShouldBe(pointed.Id);
                links[droppedEarlier.Id].ShouldBeNull();
                links[droppedLater.Id].ShouldBeNull();
                links[keptByJoinOrder.Id].ShouldBe(unpointed.Id);
                links[droppedLatest.Id].ShouldBeNull();
            }
        }
        finally
        {
            await using var db = CreateDbContext();
            await db.Database.MigrateAsync(_cancellationToken);
        }
    }

    private async Task<Guid> SeedUserAsync(string name)
    {
        await using var db = CreateDbContext();
        var user = User.Create($"{name}@caroteka.test", name, "placeholder-hash", Now);
        db.Users.Add(user);
        await db.SaveChangesAsync(_cancellationToken);
        return user.Id;
    }

    private ApplicationDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
        builder.UseCarotekaPostgres(Database.ConnectionString);
        return new ApplicationDbContext(builder.Options);
    }
}
