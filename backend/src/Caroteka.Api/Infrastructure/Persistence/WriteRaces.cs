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

    public static Exception? Translate(DbUpdateException exception, string conflictMessage, string missingReferenceMessage) =>
        exception switch
        {
            DbUpdateConcurrencyException => new ConflictException(conflictMessage),
            { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => new ConflictException(conflictMessage),
            { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => new DomainException(missingReferenceMessage),
            _ => null,
        };
}
