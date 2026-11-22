using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Characters;
using Caroteka.Domain.Compendium;
using Caroteka.Domain.Identity;
using Caroteka.Domain.Spellbooks;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Integration.Spellbooks;

public class SpellbooksSchemaTests(PostgresFixture database) : DatabaseTest(database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Foreign_keys_and_constraints_have_the_intended_delete_rules()
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT conname, contype::text, confdeltype::text, condeferrable, condeferred
            FROM pg_constraint
            WHERE conrelid IN ('spellbooks'::regclass, 'spellbook_spells'::regclass) AND contype IN ('f', 'u', 'c')
            ORDER BY conname
            """,
            connection);

        var constraints = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(_cancellationToken))
        {
            while (await reader.ReadAsync(_cancellationToken))
            {
                constraints.Add($"{reader.GetString(0)} {reader.GetString(1)} {reader.GetString(2).Trim()} {reader.GetBoolean(3)} {reader.GetBoolean(4)}");
            }
        }

        constraints.ShouldBe(
        [
            "ck_spellbook_spells_position c  False False",
            "ck_spellbooks_title c  False False",
            "fk_spellbook_spells_spellbooks_spellbook_id f c False False",
            "fk_spellbook_spells_spells_spell_id f c False False",
            "fk_spellbooks_characters_character_id f n False False",
            "fk_spellbooks_users_owner_user_id f r False False",
            "uq_spellbook_spells_position u  True True",
        ]);
    }

    [Fact]
    public async Task Reorder_spell_delete_character_delete_and_book_delete_keep_rows_consistent()
    {
        Guid ownerId, characterId, firstSpellId, secondSpellId, spellbookId;
        await using (var db = CreateDbContext())
        {
            var owner = User.Create("books@caroteka.test", "books", "placeholder-hash", Now);
            var character = Character.Create(owner.Id, "Elara", "Wizard", "Elf", null, null, new Caroteka.Domain.Characters.AbilityScores(), 8, Now);
            var first = Spell.CreateCustom(Guid.CreateVersion7(), owner.Id, "cs", Content("Měsíční závoj"), Now);
            var second = Spell.CreateCustom(Guid.CreateVersion7(), owner.Id, "cs", Content("Hvězdný prach"), Now);
            db.AddRange(owner, character, first, second);
            await db.SaveChangesAsync(_cancellationToken);

            var spellbook = Spellbook.Create(owner.Id, "Kniha", character.Id, [first.Id, second.Id], Now);
            db.Spellbooks.Add(spellbook);
            await db.SaveChangesAsync(_cancellationToken);

            (ownerId, characterId, firstSpellId, secondSpellId, spellbookId) = (owner.Id, character.Id, first.Id, second.Id, spellbook.Id);
        }

        await using (var db = CreateDbContext())
        {
            var spellbook = await db.Spellbooks.Include(book => book.Spells).SingleAsync(book => book.Id == spellbookId, _cancellationToken);
            spellbook.Update("Kniha", characterId, [secondSpellId, firstSpellId], Now.AddMinutes(1));
            await db.SaveChangesAsync(_cancellationToken);
        }

        (await SpellIdsInOrderAsync(spellbookId)).ShouldBe([secondSpellId, firstSpellId]);

        await ExecuteAsync("DELETE FROM spells WHERE id = @id", firstSpellId);
        (await SpellIdsInOrderAsync(spellbookId)).ShouldBe([secondSpellId]);

        await ExecuteAsync("DELETE FROM characters WHERE id = @id", characterId);
        await using (var db = CreateDbContext())
        {
            (await db.Spellbooks.AsNoTracking().SingleAsync(book => book.Id == spellbookId, _cancellationToken)).CharacterId.ShouldBeNull();
        }

        await ExecuteAsync("DELETE FROM spellbooks WHERE id = @id", spellbookId);
        await using (var db = CreateDbContext())
        {
            (await db.SpellbookSpells.CountAsync(_cancellationToken)).ShouldBe(0);
            (await db.Spells.IgnoreQueryFilters().CountAsync(spell => spell.OwnerUserId == ownerId, _cancellationToken)).ShouldBe(1);
        }
    }

    private static CustomSpellContent Content(string name) =>
        new(name, 1, "Illusion", "1 akce", "Sebe", "V", "Okamžité", null, false, false, null, null, null);

    private async Task<List<Guid>> SpellIdsInOrderAsync(Guid spellbookId)
    {
        await using var db = CreateDbContext();
        return await db.SpellbookSpells.AsNoTracking()
            .Where(entry => entry.SpellbookId == spellbookId)
            .OrderBy(entry => entry.Position)
            .Select(entry => entry.SpellId)
            .ToListAsync(_cancellationToken);
    }

    private async Task ExecuteAsync(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(_cancellationToken);
    }

    private ApplicationDbContext CreateDbContext()
    {
        var builder = new DbContextOptionsBuilder<ApplicationDbContext>();
        builder.UseCarotekaPostgres(Database.ConnectionString);
        return new ApplicationDbContext(builder.Options);
    }
}
