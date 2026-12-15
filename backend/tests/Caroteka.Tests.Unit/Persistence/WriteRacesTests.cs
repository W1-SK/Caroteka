using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Tests.Unit.Persistence;

public class WriteRacesTests
{
    [Fact]
    public void Unique_violation_becomes_a_conflict()
    {
        var translated = WriteRaces.Translate(Failure(PostgresErrorCodes.UniqueViolation), "conflict", "missing");

        translated.ShouldBeOfType<ConflictException>().Message.ShouldBe("conflict");
    }

    [Fact]
    public void Deadlock_becomes_a_conflict()
    {
        var translated = WriteRaces.Translate(Failure(PostgresErrorCodes.DeadlockDetected), "conflict", "missing");

        translated.ShouldBeOfType<ConflictException>().Message.ShouldBe("conflict");
    }

    [Fact]
    public async Task Deadlock_on_the_first_attempt_is_retried_once()
    {
        await using var db = new DbContext(new DbContextOptionsBuilder().UseNpgsql("Host=localhost").Options);
        var calls = 0;

        var result = await WriteRaces.RetryOnceOnConflictAsync(
            db,
            _ => ++calls == 1 ? throw Failure(PostgresErrorCodes.DeadlockDetected) : Task.FromResult("saved"),
            "conflict",
            "missing",
            TestContext.Current.CancellationToken);

        result.ShouldBe("saved");
        calls.ShouldBe(2);
    }

    [Fact]
    public async Task Deadlock_on_the_retry_becomes_a_conflict()
    {
        await using var db = new DbContext(new DbContextOptionsBuilder().UseNpgsql("Host=localhost").Options);

        var exception = await Should.ThrowAsync<ConflictException>(() => WriteRaces.RetryOnceOnConflictAsync(
            db,
            _ => Task.FromException<int>(Failure(PostgresErrorCodes.DeadlockDetected)),
            "conflict",
            "missing",
            TestContext.Current.CancellationToken));

        exception.Message.ShouldBe("conflict");
    }

    [Fact]
    public void Concurrency_failure_becomes_a_conflict()
    {
        var translated = WriteRaces.Translate(new DbUpdateConcurrencyException("0 rows affected"), "conflict", "missing");

        translated.ShouldBeOfType<ConflictException>().Message.ShouldBe("conflict");
    }

    [Fact]
    public void Foreign_key_violation_becomes_a_domain_error_with_the_generic_message()
    {
        var translated = WriteRaces.Translate(Failure(PostgresErrorCodes.ForeignKeyViolation), "conflict", "missing");

        translated.ShouldBeOfType<DomainException>().Message.ShouldBe("missing");
    }

    [Theory]
    [InlineData(PostgresErrorCodes.CheckViolation)]
    [InlineData(PostgresErrorCodes.NotNullViolation)]
    public void Other_database_errors_are_not_translated(string sqlState)
    {
        WriteRaces.Translate(Failure(sqlState), "conflict", "missing").ShouldBeNull();
        WriteRaces.Translate(new DbUpdateException("no inner exception"), "conflict", "missing").ShouldBeNull();
    }

    private static DbUpdateException Failure(string sqlState) =>
        new("save failed", new PostgresException("constraint failed", "ERROR", "ERROR", sqlState));
}
