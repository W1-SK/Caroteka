using Npgsql;

namespace Caroteka.Tests.Integration.Database;

// Race tests park requests behind a lock held by the test; this waits until the expected number of backends queue.
public static class RowLockWaits
{
    public static async Task WaitForBlockedBackendsAsync(string connectionString, int count, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
            connection);

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while ((long)(await command.ExecuteScalarAsync(cancellationToken))! < count)
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Fewer than {count} backends blocked on a lock.");
            }

            await Task.Delay(25, cancellationToken);
        }
    }
}
