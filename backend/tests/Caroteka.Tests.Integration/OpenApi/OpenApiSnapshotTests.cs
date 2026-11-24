using System.Net;
using System.Text.Json.Nodes;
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
    public async Task Every_operation_declares_security_and_shared_error_responses()
    {
        using var factory = new CarotekaApiFactory().WithSetting("ApiDocs:Enabled", "true");
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json", _cancellationToken);
        var paths = JsonNode.Parse(json)!["paths"]!.AsObject();

        // The compendium serves official content only, so its responses never depend on the caller.
        string[] collections = ["spells", "monsters", "items", "classes", "races", "backgrounds", "feats", "conditions", "books", "adventures"];
        HashSet<string> anonymous =
        [
            "POST /auth/register", "POST /auth/login", "POST /auth/refresh", "GET /campaigns/invite/{code}",
            "GET /search", "GET /search/filters",
            .. collections.SelectMany(collection => new[] { $"GET /{collection}", $"GET /{collection}/{{id}}" }),
        ];
        HashSet<string> optionalBearer = ["GET /characters/{id}"];
        var seen = new HashSet<string>();

        foreach (var (path, item) in paths)
        {
            foreach (var (method, operation) in item!.AsObject())
            {
                var name = $"{method.ToUpperInvariant()} {path}";
                seen.Add(name);
                var security = operation!["security"].ShouldNotBeNull(name).AsArray();
                var responses = operation["responses"]!.AsObject();

                responses.ContainsKey("429").ShouldBeTrue(name);
                responses["429"]!["headers"]?["Retry-After"].ShouldNotBeNull(name);
                if (operation["requestBody"] is not null)
                {
                    responses.ContainsKey("400").ShouldBeTrue(name);
                }

                if (anonymous.Contains(name))
                {
                    security.Count.ShouldBe(0, name);
                    continue;
                }

                // Optional bearer is an empty requirement next to bearerAuth; everything else requires the token.
                var optional = security.Count == 2 && security[0]!.AsObject().Count == 0;
                optional.ShouldBe(optionalBearer.Contains(name), name);
                security[^1]!.AsObject().ContainsKey("bearerAuth").ShouldBeTrue(name);
                if (!optional)
                {
                    security.Count.ShouldBe(1, name);
                    responses.ContainsKey("401").ShouldBeTrue(name);
                }
            }
        }

        anonymous.Concat(optionalBearer).Except(seen).ShouldBeEmpty();
    }

    [Fact]
    public async Task Obsolete_dto_aliases_are_marked_deprecated()
    {
        using var factory = new CarotekaApiFactory().WithSetting("ApiDocs:Enabled", "true");
        var json = await factory.CreateClient().GetStringAsync("/openapi/v1.json", _cancellationToken);
        var schemas = JsonNode.Parse(json)!["components"]!["schemas"]!;

        foreach (var alias in new[] { "stats", "spells", "subclassName" })
        {
            schemas["CharacterDetailDto"]!["properties"]![alias]!["deprecated"]!.GetValue<bool>().ShouldBeTrue(alias);
        }

        schemas["CharacterDetailDto"]!["properties"]!["abilityScores"]!["deprecated"].ShouldBeNull();
        schemas["InventoryItemDto"]!["properties"]!["itemName"]!["deprecated"]!.GetValue<bool>().ShouldBeTrue();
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
