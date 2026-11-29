using Caroteka.Tests.Integration.Database;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

public class IdentitySchemaTests(PostgresFixture database) : DatabaseTest(database)
{
    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task User_roles_rejects_unknown_role_name()
    {
        await using var connection = await OpenAsync();
        var userId = Guid.NewGuid();
        await InsertUserAsync(connection, userId, "rolecheck@caroteka.test", "rolecheck");

        await using var command = new NpgsqlCommand(
            "INSERT INTO user_roles (user_id, role) VALUES (@userId, 'SuperAdmin')",
            connection);
        command.Parameters.AddWithValue("userId", userId);

        var exception = await Should.ThrowAsync<PostgresException>(() => command.ExecuteNonQueryAsync(_cancellationToken));
        exception.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        exception.ConstraintName.ShouldBe("ck_user_roles_role");
    }

    [Fact]
    public async Task Normalized_email_and_username_must_be_unique()
    {
        await using var connection = await OpenAsync();
        await InsertUserAsync(connection, Guid.NewGuid(), "unique@caroteka.test", "unique_user");

        var duplicateEmail = await Should.ThrowAsync<PostgresException>(() =>
            InsertUserAsync(connection, Guid.NewGuid(), "unique@caroteka.test", "other_user"));
        duplicateEmail.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);

        var duplicateName = await Should.ThrowAsync<PostgresException>(() =>
            InsertUserAsync(connection, Guid.NewGuid(), "other@caroteka.test", "unique_user"));
        duplicateName.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Deleting_user_owning_homebrew_is_restricted()
    {
        await using var connection = await OpenAsync();
        var userId = Guid.NewGuid();
        await InsertUserAsync(connection, userId, "owner@caroteka.test", "hb_owner");

        await using (var insertSpell = new NpgsqlCommand(
            $"""
            INSERT INTO spells (id, key, language, name, source, is_srd, content_origin, owner_user_id, data_json,
                level, school, school_token, casting_time, range, components, duration, is_ritual, requires_concentration,
                classes, damage_types, saving_throws, updated_at)
            VALUES (gen_random_uuid(), 'owner-spark|hb:{userId:D}', 'en', 'Owner Spark', 'HB', false, 'Homebrew', @owner, '{"{}"}'::jsonb,
                1, 'Evocation', 'evocation', '1 action', 'Self', 'V', 'Instantaneous', false, false, '{"{}"}', '{"{}"}', '{"{}"}', now())
            """,
            connection))
        {
            insertSpell.Parameters.AddWithValue("owner", userId);
            await insertSpell.ExecuteNonQueryAsync(_cancellationToken);
        }

        await using var deleteUser = new NpgsqlCommand("DELETE FROM users WHERE id = @id", connection);
        deleteUser.Parameters.AddWithValue("id", userId);

        var exception = await Should.ThrowAsync<PostgresException>(() => deleteUser.ExecuteNonQueryAsync(_cancellationToken));
        exception.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(Database.ConnectionString);
        await connection.OpenAsync(_cancellationToken);
        return connection;
    }

    private async Task InsertUserAsync(NpgsqlConnection connection, Guid id, string normalizedEmail, string normalizedUserName)
    {
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO users (id, email, normalized_email, user_name, normalized_user_name, password_hash, security_stamp, created_at)
            VALUES (@id, @email, @email, @name, @name, 'hash', gen_random_uuid(), now())
            """,
            connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("email", normalizedEmail);
        command.Parameters.AddWithValue("name", normalizedUserName);
        await command.ExecuteNonQueryAsync(_cancellationToken);
    }
}
