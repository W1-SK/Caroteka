using Npgsql;
using Respawn;

namespace Caroteka.Tests.Integration.Database;

public class DatabaseFixtureTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migrations_are_applied_once_for_the_run()
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("""SELECT migration_id FROM "__EFMigrationsHistory" """, connection);

        var migrations = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(_cancellationToken);
        while (await reader.ReadAsync(_cancellationToken))
        {
            migrations.Add(reader.GetString(0));
        }

        migrations.ShouldContain(id => id.EndsWith("_Initial", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Reset_clears_data_but_keeps_migration_history()
    {
        await using var connection = await OpenAsync();
        await ExecuteAsync(connection, "CREATE TABLE respawn_probe (id int PRIMARY KEY); INSERT INTO respawn_probe VALUES (1), (2);");

        try
        {
            var respawner = await Respawner.CreateAsync(connection, PostgresFixture.RespawnOptions);
            await respawner.ResetAsync(connection);

            (await CountAsync(connection, "respawn_probe")).ShouldBe(0);
            (await CountAsync(connection, "\"__EFMigrationsHistory\"")).ShouldBeGreaterThan(0);
        }
        finally
        {
            await ExecuteAsync(connection, "DROP TABLE respawn_probe;");
        }
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        return connection;
    }

    private async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(_cancellationToken);
    }

    private async Task<long> CountAsync(NpgsqlConnection connection, string table)
    {
        await using var command = new NpgsqlCommand($"SELECT count(*) FROM {table}", connection);
        return (long)(await command.ExecuteScalarAsync(_cancellationToken))!;
    }
}
