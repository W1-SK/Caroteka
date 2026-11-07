using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.OpenApi;

namespace Caroteka.Api.Infrastructure.OpenApi;

// Carries [Obsolete] DTO aliases into the contract as deprecated properties. It runs on the finished document
// because referenced property types only become $ref after schema transformers have run.
internal static class DeprecatedProperties
{
    // Component schemas are keyed by simple type name; types sharing a name are all checked against that schema.
    private static readonly Lazy<ILookup<string, Type>> DtoTypes = new(() =>
        typeof(DeprecatedProperties).Assembly.GetTypes()
            .Where(type => type.IsPublic && type.GetProperties().Any(property => property.IsDefined(typeof(ObsoleteAttribute))))
            .ToLookup(type => type.Name));

    public static void Apply(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return;
        }

        foreach (var types in DtoTypes.Value)
        {
            if (!schemas.TryGetValue(types.Key, out var schema) || schema is not OpenApiSchema { Properties: { } properties })
            {
                continue;
            }

            foreach (var property in types.SelectMany(type => type.GetProperties()))
            {
                var key = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name
                    ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                if (property.GetCustomAttribute<ObsoleteAttribute>() is not { } obsolete
                    || !properties.TryGetValue(key, out var propertySchema))
                {
                    continue;
                }

                // OpenAPI 3.0 ignores siblings of $ref, so a referenced type is wrapped in allOf to carry the flag.
                var target = propertySchema as OpenApiSchema ?? new OpenApiSchema { AllOf = [propertySchema] };
                target.Deprecated = true;
                target.Description = obsolete.Message;
                properties[key] = target;
            }
        }
    }
}
