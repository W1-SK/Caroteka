using System.Net.Http.Json;
using System.Text.Json;
using Caroteka.Importer;
using Caroteka.Tests.Integration.Database;
using Caroteka.Tests.Integration.Importer;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.Compendium;

// Every test starts from the imported fixture data set (full scope, English + Czech).
public abstract class CompendiumApiTest(PostgresFixture database) : DatabaseTest(database)
{
    private CarotekaApiFactory? _factory;

    protected CancellationToken CancellationToken { get; } = TestContext.Current.CancellationToken;

    private protected virtual ImportScope Scope => ImportScope.Full;

    protected HttpClient Client { get; private set; } = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var report = await FixtureImport.RunAsync(Database.ConnectionString, Scope, CancellationToken);
        report.HasFailures.ShouldBeFalse(report.Render(dryRun: false));

        _factory = Configure(Database.CreateFactory());
        Client = _factory.CreateClient();
    }

    protected virtual CarotekaApiFactory Configure(CarotekaApiFactory factory) => factory;

    protected Task<JsonElement> GetJsonAsync(string url) => Client.GetFromJsonAsync<JsonElement>(url, CancellationToken);

    protected async Task<string[]> GetKeysAsync(string url)
    {
        var page = await GetJsonAsync(url);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("key").GetString()!)];
    }

    protected async Task<string[]> GetNamesAsync(string url)
    {
        var page = await GetJsonAsync(url);
        return [.. page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];
    }

    public override async ValueTask DisposeAsync()
    {
        Client.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await base.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}
