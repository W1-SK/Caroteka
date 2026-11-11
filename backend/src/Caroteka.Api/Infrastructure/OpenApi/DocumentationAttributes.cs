namespace Caroteka.Api.Infrastructure.OpenApi;

// Marks a query parameter as required in the OpenAPI document; the validator enforces it with a 422.
[AttributeUsage(AttributeTargets.Property)]
public sealed class DocumentedAsRequiredAttribute : Attribute;

// Publishes the allowed values of a query parameter or body property as an enum; the validator enforces them with a 422.
[AttributeUsage(AttributeTargets.Property)]
public sealed class DocumentedValuesAttribute(params string[] values) : Attribute
{
    public IReadOnlyList<string> Values { get; } = values;
}

// Marks an anonymous endpoint whose response depends on the caller when a bearer token is sent
// (own private characters, own homebrew); the document lists the token as optional.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DocumentedOptionalAuthenticationAttribute : Attribute;
