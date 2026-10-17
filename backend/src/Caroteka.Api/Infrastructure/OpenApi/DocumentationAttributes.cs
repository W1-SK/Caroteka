namespace Caroteka.Api.Infrastructure.OpenApi;

// Marks a query parameter as required in the OpenAPI document; the validator enforces it with a 422.
[AttributeUsage(AttributeTargets.Property)]
public sealed class DocumentedAsRequiredAttribute : Attribute;

// Publishes the allowed values of a query parameter as an enum; the validator enforces them with a 422.
[AttributeUsage(AttributeTargets.Property)]
public sealed class DocumentedValuesAttribute(params string[] values) : Attribute
{
    public IReadOnlyList<string> Values { get; } = values;
}
