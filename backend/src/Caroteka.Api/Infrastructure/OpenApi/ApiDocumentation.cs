using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace Caroteka.Api.Infrastructure.OpenApi;

public static class ApiDocumentation
{
    public const string DocumentName = "v1";
    public const string EnabledSetting = "ApiDocs:Enabled";
    public const string BearerSchemeName = "bearerAuth";

    private const string PathPrefix = "/" + ApiRoutes.Prefix;

    // Scalar renders inline scripts and styles, so it needs a looser policy than the API itself.
    private const string DocsContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; " +
        "frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi(DocumentName, options =>
        {
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0;
            options.ShouldInclude = description =>
                description.RelativePath?.StartsWith(ApiRoutes.Prefix + "/", StringComparison.Ordinal) == true
                && (description.GroupName is null || description.GroupName == DocumentName);
            options.AddDocumentTransformer(DescribeDocument);
            options.AddOperationTransformer(DescribeQueryParameters);
        });

        // Schema generation reads these options; numbers are numbers, not "integer or numeric string".
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

        return services;
    }

    public static WebApplication UseApiDocumentation(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(EnabledSetting))
        {
            return app;
        }

        app.UseWhen(
            context => context.Request.Path.StartsWithSegments("/scalar", StringComparison.OrdinalIgnoreCase),
            branch => branch.Use((context, next) =>
            {
                context.Response.Headers.ContentSecurityPolicy = DocsContentSecurityPolicy;
                return next(context);
            }));

        app.MapOpenApi("/openapi/{documentName}.json");
        app.MapOpenApi("/openapi/{documentName}.yaml");
        app.MapScalarApiReference("/scalar", options => options
            .WithTitle("Čarotéka API")
            .WithOpenApiRoutePattern("/openapi/{documentName}.json"));
        app.MapGet("/docs", () => Results.Redirect($"/scalar/{DocumentName}")).ExcludeFromDescription();

        return app;
    }

    // Query binding is case-insensitive, but the document should show the camelCase names clients send;
    // computed [BindNever] members of query objects are not parameters at all.
    private static Task DescribeQueryParameters(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.Parameters is null)
        {
            return Task.CompletedTask;
        }

        var unbindable = context.Description.ParameterDescriptions
            .Where(parameter => parameter.ModelMetadata is { IsBindingAllowed: false })
            .Select(parameter => parameter.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var parameter in operation.Parameters.ToList())
        {
            if (parameter.In != ParameterLocation.Query)
            {
                continue;
            }

            if (parameter.Name is { } name && unbindable.Contains(name))
            {
                operation.Parameters.Remove(parameter);
            }
            else if (parameter is OpenApiParameter concrete && concrete.Name is not null)
            {
                concrete.Name = JsonNamingPolicy.CamelCase.ConvertName(concrete.Name);
            }
        }

        return Task.CompletedTask;
    }

    private static Task DescribeDocument(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "Čarotéka API",
            Version = "1.0.0",
            Description = "REST API for Čarotéka: D&D 5e (2014) compendium, characters and campaigns.",
        };

        var servers = new List<OpenApiServer>();

        // Lets the docs UI call the API on whatever host serves it; kept out of the committed snapshot.
        if (context.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            servers.Add(new OpenApiServer { Url = PathPrefix, Description = "Current host" });
        }

        servers.Add(new OpenApiServer
        {
            Url = "https://{api_host}" + PathPrefix,
            Description = "API server",
            Variables = new Dictionary<string, OpenApiServerVariable>
            {
                ["api_host"] = new() { Default = "api.caroteka.cz", Description = "Host name of the API server." },
            },
        });

        document.Servers = servers;

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[BearerSchemeName] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Access token issued at login or refresh.",
        };

        // Paths are relative to the server URL, which already carries the /api/v1 prefix.
        var paths = new OpenApiPaths();
        foreach (var (path, item) in document.Paths)
        {
            var relative = path.StartsWith(PathPrefix, StringComparison.Ordinal) ? path[PathPrefix.Length..] : path;
            paths[relative.Length == 0 ? "/" : relative] = item;
        }

        document.Paths = paths;

        return Task.CompletedTask;
    }
}
