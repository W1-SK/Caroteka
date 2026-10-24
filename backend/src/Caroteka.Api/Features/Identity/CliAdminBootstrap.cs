using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Persistence;
using Caroteka.Domain.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Identity;

public static partial class CliAdminBootstrap
{
    public static bool IsAdminCommand(string[] args) =>
        args.Length >= 2
        && string.Equals(args[0], "admin", StringComparison.Ordinal)
        && string.Equals(args[1], "grant", StringComparison.Ordinal);

    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
    {
        var builder = Host.CreateApplicationBuilder(args[2..]);
        builder.Services.AddSingleton<IValidateOptions<DatabaseOptions>, DatabaseOptionsValidator>();
        builder.Services.AddOptions<DatabaseOptions>()
            .BindConfiguration(DatabaseOptions.SectionName)
            .ValidateOnStart();
        builder.Services.AddPersistence();

        using var host = builder.Build();
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CliAdminBootstrap");

        var email = ParseEmail(args[2..]);
        if (email is null)
        {
            LogUsageError(logger);
            return 1;
        }

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await GrantAdminAsync(db, email, logger, cancellationToken);
    }

    public static async Task<int> GrantAdminAsync(
        ApplicationDbContext db,
        string email,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalizedEmail))
        {
            LogUsageError(logger);
            return 1;
        }

        var user = await db.Users
            .Include(candidate => candidate.Roles)
            .SingleOrDefaultAsync(candidate => candidate.NormalizedEmail == normalizedEmail, cancellationToken);

        if (user is null)
        {
            LogUserNotFound(logger, normalizedEmail);
            return 1;
        }

        if (user.Roles.Any(assignment => assignment.Role == AppRole.Admin))
        {
            LogAlreadyAdmin(logger, user.Id);
            return 0;
        }

        user.GrantRole(AppRole.Admin);
        await db.SaveChangesAsync(cancellationToken);
        LogGranted(logger, user.Id);
        return 0;
    }

    private static string? ParseEmail(string[] args)
    {
        string? email = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--email" && i + 1 < args.Length)
            {
                email = args[++i];
            }
            else if (args[i].StartsWith("--email=", StringComparison.Ordinal))
            {
                email = args[i]["--email=".Length..];
            }
            else if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                // Allow host configuration flags such as --ConnectionStrings:Default=... or --environment Production.
                if (!args[i].Contains('=', StringComparison.Ordinal) && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    i++;
                }
            }
            else
            {
                return null;
            }
        }

        return string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Usage: admin grant --email <email>")]
    private static partial void LogUsageError(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "No user found with email {NormalizedEmail}")]
    private static partial void LogUserNotFound(ILogger logger, string normalizedEmail);

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} already has the Admin role")]
    private static partial void LogAlreadyAdmin(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted Admin role to user {UserId}")]
    private static partial void LogGranted(ILogger logger, Guid userId);
}
