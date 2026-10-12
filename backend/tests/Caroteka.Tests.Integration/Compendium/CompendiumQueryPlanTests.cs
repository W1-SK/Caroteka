using System.Data.Common;
using System.Text;
using Caroteka.Api.Features.Compendium.Spells;
using Caroteka.Tests.Integration.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Caroteka.Tests.Integration.Compendium;

// Proves that the SQL EF generates for the filters matches the index definitions, on a table padded to a
// realistic size so the planner has a reason to prefer the indexes over a sequential scan.
public class CompendiumQueryPlanTests(PostgresFixture database) : CompendiumApiTest(database)
{
    [Theory]
    [InlineData("className", "ix_spells_classes")]
    [InlineData("damageType", "ix_spells_damage_types")]
    [InlineData("search", "ix_spells_name_trgm")]
    [InlineData("search", "ix_spells_original_name_trgm")]
    public async Task Spell_filters_use_their_indexes(string filter, string index)
    {
        var query = filter switch
        {
            "className" => new SpellQuery { ClassName = "wizard", Language = "en" },
            "damageType" => new SpellQuery { DamageType = "fire", Language = "en" },
            _ => new SpellQuery { Search = "ohniv", Language = "en" },
        };

        var plan = await ExplainAsync(query);

        plan.ShouldContain(index, Case.Sensitive, plan);
    }

    private async Task<string> ExplainAsync(SpellQuery query)
    {
        await using var factory = Database.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var spells = scope.ServiceProvider.GetRequiredService<SpellQueries>();
        var db = scope.ServiceProvider.GetRequiredService<Caroteka.Api.Infrastructure.Persistence.ApplicationDbContext>();

        await using var command = spells.Filter(query).CreateDbCommand();
        await db.Database.OpenConnectionAsync(CancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, data_json, level, school, school_token,
                casting_time, range, components, duration, is_ritual, requires_concentration, classes, damage_types, saving_throws)
            SELECT gen_random_uuid(), 'padding-' || n || '|tst', 'en', 'Padding ' || n, 'TST', false, 'Full', '{{}}', n % 10,
                'Abjuration', 'abjuration', '1 action', 'Self', 'V', 'Instantaneous', false, false,
                ARRAY['cleric'], ARRAY['cold'], ARRAY['wis']
            FROM generate_series(1, 5000) AS n;
            ANALYZE spells;
            """,
            CancellationToken);

        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = "EXPLAIN " + command.CommandText;

        var plan = new StringBuilder();
        await using DbDataReader reader = await command.ExecuteReaderAsync(CancellationToken);
        while (await reader.ReadAsync(CancellationToken))
        {
            plan.AppendLine(reader.GetString(0));
        }

        return plan.ToString();
    }
}
