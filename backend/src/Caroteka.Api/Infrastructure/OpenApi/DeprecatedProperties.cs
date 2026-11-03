using System.Reflection;
using System.Text.Json;
using Microsoft.OpenApi;

namespace Caroteka.Api.Infrastructure.OpenApi;

// Carries [Obsolete] DTO aliases into the contract as deprecated properties. It runs on the finished document
// because referenced property types only become $ref after schema transformers have run.
internal static class DeprecatedProperties
{
    private static readonly Lazy<IReadOnlyDictionary<string, Type>> DtoTypes = new(() =>
        typeof(DeprecatedProperties).Assembly.GetTypes()
            .Where(type => type.IsPublic && type.GetProperties().Any(property => property.IsDefined(typeof(ObsoleteAttribute))))
            .ToDictionary(type => type.Name));

    public static void Apply(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return;
        }

        foreach (var (name, type) in DtoTypes.Value)
        {
            if (!schemas.TryGetValue(name, out var schema) || schema is not OpenApiSchema { Properties: { } properties })
            {
                continue;
            }

            foreach (var property in type.GetProperties())
            {
                var key = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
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
