using Caroteka.Api.Infrastructure.Errors;
using Caroteka.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Caroteka.Api.Infrastructure.Persistence;

// A row checked before SaveChanges can be changed or deleted by a parallel request before the write lands.
// Services that know which races are possible translate the resulting database errors locally; anything else
// stays a 500, so an unexpected constraint failure is never silently turned into a client error.
internal static class WriteRaces
{
    public static async Task SaveChangesAsync(
        DbContext db,
        string conflictMessage,
        string missingReferenceMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (Translate(exception, conflictMessage, missingReferenceMessage) is { } translated)
        {
            throw translated;
        }
    }

    // For check-then-write operations whose checks already produce the right answer once they see the committed state:
    // after a conflict the operation runs once more, so a client racing a parallel request gets what a sequential
    // request would get (an idempotent success or the operation's own 404/409/422) rather than a generic conflict.
    // The operation must do all its reads and its SaveChanges itself, and nothing else may be tracked by the context.
    public static async Task<T> RetryOnceOnConflictAsync<T>(
        DbContext db,
        Func<CancellationToken, Task<T>> operation,
        string conflictMessage,
        string missingReferenceMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            return await operation(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsConflict(exception))
        {
            db.ChangeTracker.Clear();
        }
        catch (DbUpdateException exception) when (Translate(exception, conflictMessage, missingReferenceMessage) is { } translated)
        {
            throw translated;
        }

        try
        {
            return await operation(cancellationToken);
        }
        catch (DbUpdateException exception) when (Translate(exception, conflictMessage, missingReferenceMessage) is { } translated)
        {
            throw translated;
        }
    }

    public static Task RetryOnceOnConflictAsync(
        DbContext db,
        Func<CancellationToken, Task> operation,
        string conflictMessage,
        string missingReferenceMessage,
        CancellationToken cancellationToken) =>
        RetryOnceOnConflictAsync(
            db,
            async token =>
            {
                await operation(token);
                return true;
            },
            conflictMessage,
            missingReferenceMessage,
            cancellationToken);

    public static Exception? Translate(DbUpdateException exception, string conflictMessage, string missingReferenceMessage) =>
        exception switch
        {
            _ when IsConflict(exception) => new ConflictException(conflictMessage),
            { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => new DomainException(missingReferenceMessage),
            _ => null,
        };

    // PostgreSQL aborts one side of a deadlock between two racing writers; rerunning it is as safe as after a
    // unique violation, because the aborted transaction left nothing behind.
    private static bool IsConflict(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.DeadlockDetected,
        };
}
