using System.Net;
using Caroteka.Tests.Integration.Infrastructure;

namespace Caroteka.Tests.Integration.OpenApi;

public class OpenApiSnapshotTests
{
    private const string UpdateVariable = "UPDATE_OPENAPI_SNAPSHOT";

    private readonly CancellationToken _cancellationToken = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Runtime_document_matches_committed_snapshot()
    {
        using var factory = new CarotekaApiFactory().WithSetting("ApiDocs:Enabled", "true");
        using var client = factory.CreateClient();

        var actual = Normalize(await client.GetStringAsync("/openapi/v1.yaml", _cancellationToken));
        var snapshotPath = FindSnapshotPath();

        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
        {
            await File.WriteAllTextAsync(snapshotPath, actual, _cancellationToken);
            return;
        }

        var expected = File.Exists(snapshotPath) ? Normalize(await File.ReadAllTextAsync(snapshotPath, _cancellationToken)) : "";

        actual.ShouldBe(
            expected,
            $"The API contract changed. If intended, regenerate backend/docs/openapi.yaml with " +
            $"`{UpdateVariable}=1 dotnet test --solution backend/Caroteka.slnx` and record the change in FRONTEND_CHANGES.md.");
    }

    [Fact]
    public async Task Test_only_endpoints_appear_only_when_registered()
    {
        using var production = new CarotekaApiFactory().WithSetting("ApiDocs:Enabled", "true");
        using var withTestEndpoints = new TestEndpointsFactory().WithSetting("ApiDocs:Enabled", "true");

        var productionDocument = await production.CreateClient().GetStringAsync("/openapi/v1.yaml", _cancellationToken);
        var testDocument = await withTestEndpoints.CreateClient().GetStringAsync("/openapi/v1.yaml", _cancellationToken);

        testDocument.ShouldContain("/test/paged");
        productionDocument.ShouldNotContain("/test/");
    }

    [Fact]
    public async Task Development_document_adds_a_relative_server()
    {
        using var factory = new CarotekaApiFactory()
            .WithEnvironment("Development")
            .WithSetting("ApiDocs:Enabled", "true");

        var document = await factory.CreateClient().GetStringAsync("/openapi/v1.yaml", _cancellationToken);

        document.ShouldContain("url: /api/v1");
        document.ShouldContain("https://{api_host}/api/v1");
    }

    [Fact]
    public async Task Docs_are_disabled_unless_configured()
    {
        using var factory = new CarotekaApiFactory();
        using var client = factory.CreateClient();

        using var openApi = await client.GetAsync("/openapi/v1.json", _cancellationToken);
        using var scalar = await client.GetAsync("/scalar/v1", _cancellationToken);

        openApi.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        scalar.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Scalar_ui_gets_its_own_content_security_policy()
    {
        using var factory = new CarotekaApiFactory().WithSetting("ApiDocs:Enabled", "true");
        using var client = factory.CreateClient();

        using var scalar = await client.GetAsync("/scalar/v1", _cancellationToken);
        using var redirect = await client.GetAsync("/docs", _cancellationToken);

        scalar.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csp = string.Join(" ", scalar.Headers.GetValues("Content-Security-Policy"));
        csp.ShouldContain("script-src 'self'");
        csp.ShouldContain("frame-ancestors 'none'");
        redirect.RequestMessage!.RequestUri!.AbsolutePath.ShouldBe("/scalar/v1");
    }

    private static string Normalize(string text) => text.ReplaceLineEndings("\n").TrimEnd() + "\n";

    private static string FindSnapshotPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var docs = Path.Combine(dir.FullName, "docs");
            if (File.Exists(Path.Combine(dir.FullName, "Caroteka.slnx")))
            {
                return Path.Combine(docs, "openapi.yaml");
            }
        }

        throw new DirectoryNotFoundException("backend/Caroteka.slnx not found above " + AppContext.BaseDirectory);
    }
}
