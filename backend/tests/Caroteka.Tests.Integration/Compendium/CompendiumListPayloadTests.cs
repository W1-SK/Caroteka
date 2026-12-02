using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Tests.Integration.Database;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Caroteka.Tests.Integration.Compendium;

// Lists stay small for anonymous callers: the full source record is served by the detail endpoint only.
public class CompendiumListPayloadTests(PostgresFixture database) : CompendiumApiTest(database)
{
    private const string CommandCategory = "Microsoft.EntityFrameworkCore.Database.Command";

    [Theory]
    [MemberData(nameof(Collections))]
    public async Task List_items_omit_data_json_and_the_detail_returns_it(string collection)
    {
        foreach (var language in new[] { "en", "cs" })
        {
            var page = await GetJsonAsync($"/api/v1/{collection}?language={language}&pageSize=100");

            var items = page.GetProperty("items").EnumerateArray().ToList();
            items.ShouldNotBeEmpty();
            items.ShouldAllBe(item => item.GetProperty("dataJson").ValueKind == JsonValueKind.Null);

            var detail = await GetJsonAsync($"/api/v1/{collection}/{items[0].GetProperty("id").GetGuid()}");
            detail.GetProperty("dataJson").GetString().ShouldNotBeNullOrWhiteSpace();
        }
    }

    [Theory]
    [MemberData(nameof(Collections))]
    public async Task List_requests_never_select_the_data_json_column(string collection)
    {
        var commands = new ConcurrentQueue<string>();
        await using var factory = Database.CreateFactory()
            .WithSetting($"Logging:LogLevel:{CommandCategory}", "Information");
        using var client = factory
            .WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(new CommandCapture(commands))))
            .CreateClient();

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/v1/{collection}?language=cs&pageSize=100", CancellationToken);
        var listCommands = commands.ToArray();
        commands.Clear();
        var id = page.GetProperty("items")[0].GetProperty("id").GetGuid();
        (await client.GetAsync($"/api/v1/{collection}/{id}", CancellationToken)).EnsureSuccessStatusCode();

        listCommands.ShouldNotBeEmpty();
        listCommands.ShouldAllBe(sql => !sql.Contains("data_json"));
        commands.ShouldContain(sql => sql.Contains("data_json"));
    }

    public static TheoryData<string> Collections() =>
        ["spells", "monsters", "items", "classes", "races", "backgrounds", "feats", "conditions", "books", "adventures"];

    private sealed class CommandCapture(ConcurrentQueue<string> commands) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) =>
            categoryName == CommandCategory ? new CommandLogger(commands) : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public void Dispose()
        {
        }
    }

    private sealed class CommandLogger(ConcurrentQueue<string> commands) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            commands.Enqueue(formatter(state, exception));
    }
}
