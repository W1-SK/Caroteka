using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Caroteka.Api.Infrastructure.OpenApi;

// Responses and security that every endpoint shares through middleware rather than through its own action,
// so they are added here instead of repeating attributes on each controller.
internal static class ResponseConventions
{
    private const string ProblemJson = "application/problem+json";
    private const string ProblemSchema = "ProblemDetails";
    private const string ValidationProblemSchema = "HttpValidationProblemDetails";

    public static Task ApplyAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var anonymous = metadata.OfType<IAllowAnonymous>().Any();
        var optionalBearer = metadata.OfType<DocumentedOptionalAuthenticationAttribute>().Any();

        var bearer = new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(ApiDocumentation.BearerSchemeName, context.Document)] = [],
        };

        // An empty requirement object means "no credentials"; listing it next to bearer makes the token optional.
        operation.Security = anonymous
            ? optionalBearer ? [new OpenApiSecurityRequirement(), bearer] : []
            : [bearer];

        operation.Responses ??= new OpenApiResponses();

        if (!anonymous)
        {
            AddProblem(operation, context, "401", "Unauthorized", ProblemSchema);
        }

        // Model binding rejects unreadable JSON bodies and query values that do not convert before validation runs.
        if (operation.RequestBody is not null || operation.Parameters?.Any(parameter => parameter.In == ParameterLocation.Query) == true)
        {
            AddProblem(operation, context, "400", "Bad Request", ValidationProblemSchema);
        }

        // The per-client global limiter covers every API endpoint, on top of the stricter named policies.
        AddProblem(operation, context, "429", "Too Many Requests", ProblemSchema);
        AddRetryAfter(operation, "429", "Seconds until the rate limit window resets.");

        // Declared by the endpoints that hash passwords; the header comes from ApiExceptionHandler.
        AddRetryAfter(operation, "503", "Seconds to wait before retrying while password hashing is saturated.");

        return Task.CompletedTask;
    }

    private static void AddRetryAfter(OpenApiOperation operation, string status, string description)
    {
        if (operation.Responses!.TryGetValue(status, out var response) && response is OpenApiResponse concrete)
        {
            concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
            concrete.Headers["Retry-After"] = new OpenApiHeader
            {
                Description = description,
                Schema = new OpenApiSchema { Type = JsonSchemaType.Integer, Format = "int32" },
            };
        }
    }

    // Extension members written on every error response by ProblemDetailsSetup.
    public static void DescribeProblemExtensions(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return;
        }

        foreach (var name in new[] { ProblemSchema, ValidationProblemSchema })
        {
            if (schemas.TryGetValue(name, out var schema) && schema is OpenApiSchema concrete)
            {
                concrete.Properties ??= new Dictionary<string, IOpenApiSchema>();
                concrete.Properties["traceId"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Description = "W3C trace id of the request, for matching server logs.",
                };
                concrete.Properties["correlationId"] = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Description = "Value of the X-Correlation-Id header, generated when the client sent none.",
                };
            }
        }
    }

    private static void AddProblem(OpenApiOperation operation, OpenApiOperationTransformerContext context, string status, string description, string schema)
    {
        if (operation.Responses!.ContainsKey(status))
        {
            return;
        }

        operation.Responses[status] = new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                [ProblemJson] = new() { Schema = new OpenApiSchemaReference(schema, context.Document) },
            },
        };
    }
}
