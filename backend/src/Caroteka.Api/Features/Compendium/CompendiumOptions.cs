using Caroteka.Domain.Compendium;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Compendium;

public sealed class CompendiumOptions
{
    public const string SectionName = "Compendium";

    public string DefaultLanguage { get; set; } = CompendiumLanguage.Czech;

    // Serves only rows flagged as SRD 5.1. The importer sanitises SRD rows in both scopes (SRD names, no
    // non-SRD metadata), but in a full-scope database their text may still mention non-SRD content by name,
    // so a public deployment imports --scope srd and keeps this on. Only a private instance turns it off.
    public bool SrdOnly { get; set; } = true;
}

public sealed class CompendiumOptionsValidator : IValidateOptions<CompendiumOptions>
{
    public ValidateOptionsResult Validate(string? name, CompendiumOptions options) =>
        CompendiumLanguage.IsSupported(options.DefaultLanguage)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Compendium:DefaultLanguage must be one of: {string.Join(", ", CompendiumLanguage.All)}.");
}
