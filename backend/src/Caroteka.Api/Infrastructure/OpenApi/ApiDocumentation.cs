using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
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
            options.AddOperationTransformer(ResponseConventions.ApplyAsync);
            options.AddSchemaTransformer(DescribeAllowedValues);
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

        app.MapOpenApi("/openapi/{documentName}.json").AllowAnonymous();
        app.MapOpenApi("/openapi/{documentName}.yaml").AllowAnonymous();
        app.MapScalarApiReference("/scalar", options => options
            .WithTitle("Čarotéka API")
            .WithOpenApiRoutePattern("/openapi/{documentName}.json"))
            .AllowAnonymous();
        app.MapGet("/docs", () => Results.Redirect($"/scalar/{DocumentName}"))
            .AllowAnonymous()
            .ExcludeFromDescription();

        return app;
    }

    // Query binding is case-insensitive, but the document should show the camelCase names clients send;
    // computed [BindNever] members of query objects are not parameters at all. Required and allowed values
    // are enforced by the validators (422); the attributes only carry them into the contract.
    private static Task DescribeQueryParameters(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (operation.Parameters is null)
        {
            return Task.CompletedTask;
        }

        var descriptions = context.Description.ParameterDescriptions
            .GroupBy(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var parameter in operation.Parameters.ToList())
        {
            if (parameter.In != ParameterLocation.Query || parameter is not OpenApiParameter concrete || concrete.Name is null)
            {
                continue;
            }

            var metadata = descriptions.GetValueOrDefault(concrete.Name)?.ModelMetadata;
            if (metadata is { IsBindingAllowed: false })
            {
                operation.Parameters.Remove(parameter);
                continue;
            }

            var property = metadata?.PropertyName is { } propertyName ? metadata.ContainerType?.GetProperty(propertyName) : null;
            if (property?.GetCustomAttribute<DocumentedAsRequiredAttribute>() is not null)
            {
                concrete.Required = true;
            }

            if (property?.GetCustomAttribute<DocumentedValuesAttribute>() is { } values && concrete.Schema is OpenApiSchema schema)
            {
                schema.Enum = [.. values.Values.Select(value => (JsonNode)JsonValue.Create(value))];
            }

            concrete.Name = JsonNamingPolicy.CamelCase.ConvertName(concrete.Name);
        }

        return Task.CompletedTask;
    }

    private static Task DescribeAllowedValues(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        if (context.JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(DocumentedValuesAttribute), inherit: false)
            is [DocumentedValuesAttribute values, ..])
        {
            schema.Enum = [.. values.Values.Select(value => (JsonNode)JsonValue.Create(value))];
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

        ResponseConventions.DescribeProblemExtensions(document);
        DeprecatedProperties.Apply(document);

        return Task.CompletedTask;
    }
}
