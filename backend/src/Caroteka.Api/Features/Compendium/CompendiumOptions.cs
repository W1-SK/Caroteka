using Caroteka.Domain.Compendium;
using Microsoft.Extensions.Options;

namespace Caroteka.Api.Features.Compendium;

public sealed class CompendiumOptions
{
    public const string SectionName = "Compendium";

    public string DefaultLanguage { get; set; } = CompendiumLanguage.Czech;

    // Locks every public read to SRD 5.1 content, so a public deployment cannot leak licensed data even if the
    // database was filled with the full scope by mistake. On by default: only a private instance turns it off.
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
