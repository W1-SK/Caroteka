using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Caroteka.Api.Features.Identity;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Caroteka.Tests.Integration.Identity;

public partial class FailedLoginLoggingTests(PostgresFixture database) : DatabaseTest(database)
{
    private const string Password = "CorrectHorseBattery99!";
    private const string CommandCategory = "Microsoft.EntityFrameworkCore.Database.Command";
    private const string LoginCategory = "Caroteka.Api.Features.Identity.Login";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    private string _email = string.Empty;

    [Fact]
    public async Task Parallel_wrong_passwords_log_exactly_one_lockout_trigger()
    {
        const int attempts = 7;
        var messages = new ConcurrentQueue<(string Category, string Message)>();
        using var factory = CreateFactory(messages, out var client);
        var userId = await RegisterAsync(client, "gimli@erebor.test", "Gimli");

        await using (var connection = new NpgsqlConnection(Database.ConnectionString))
        {
            await connection.OpenAsync(_cancellationToken);
            await using var blocker = await connection.BeginTransactionAsync(_cancellationToken);
            await using (var lockRow = new NpgsqlCommand("SELECT id FROM users WHERE id = @id FOR UPDATE", connection, blocker))
            {
                lockRow.Parameters.AddWithValue("id", userId);
                await lockRow.ExecuteNonQueryAsync(_cancellationToken);
            }

            var logins = Enumerable.Range(0, attempts).Select(_ => LoginAsync(client, "WrongPassword123!")).ToArray();
            await RowLockWaits.WaitForBlockedBackendsAsync(Database.ConnectionString, attempts, _cancellationToken);
            await blocker.CommitAsync(_cancellationToken);
            (await Task.WhenAll(logins)).ShouldAllBe(status => status == HttpStatusCode.Unauthorized);
        }

        var reasons = messages
            .Where(entry => entry.Category == LoginCategory)
            .Select(entry => FailedLoginReason().Match(entry.Message))
            .Where(match => match.Success)
            .Select(match => match.Groups["reason"].Value)
            .ToList();

        reasons.Count(reason => reason == "BadPassword").ShouldBe(4);
        reasons.Count(reason => reason == "LockedOutTriggered").ShouldBe(1);
        reasons.Count(reason => reason == "LockedOut").ShouldBe(2);
    }

    [Fact]
    public async Task Wrong_password_is_counted_with_one_update_that_returns_the_new_state()
    {
        var messages = new ConcurrentQueue<(string Category, string Message)>();
        using var factory = CreateFactory(messages, out var client);
        await RegisterAsync(client, "legolas@mirkwood.test", "Legolas");
        messages.Clear();

        (await LoginAsync(client, "WrongPassword123!")).ShouldBe(HttpStatusCode.Unauthorized);

        var commands = messages.Where(entry => entry.Category == CommandCategory).Select(entry => entry.Message).ToList();
        var update = commands.FindIndex(sql => sql.Contains("UPDATE users", StringComparison.Ordinal));
        update.ShouldBeGreaterThanOrEqualTo(0);
        commands[update].ShouldContain("RETURNING");
        commands.Skip(update + 1).ShouldBeEmpty();
    }

    private CarotekaApiFactory CreateFactory(ConcurrentQueue<(string Category, string Message)> messages, out HttpClient client)
    {
        var factory = Database.CreateFactory().WithSetting($"Logging:LogLevel:{CommandCategory}", "Information");
        client = factory
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(new Capture(messages))))
            .CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        return factory;
    }

    private async Task<Guid> RegisterAsync(HttpClient client, string email, string userName)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            userName,
            password = Password,
            passwordConfirmation = Password,
        }, _cancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        _email = email;
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(_cancellationToken))!.UserId;
    }

    private async Task<HttpStatusCode> LoginAsync(HttpClient client, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = _email, password }, _cancellationToken);
        return response.StatusCode;
    }

    [GeneratedRegex(@"^Failed login for user \S+ \((?<reason>\w+)\)")]
    private static partial Regex FailedLoginReason();

    private sealed class Capture(ConcurrentQueue<(string Category, string Message)> messages) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, messages);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(string category, ConcurrentQueue<(string Category, string Message)> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            messages.Enqueue((category, formatter(state, exception)));
    }
}
