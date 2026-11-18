using System.ComponentModel;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Caroteka.Api.Infrastructure.Persistence.CompendiumDbFunctions;

namespace Caroteka.Api.Features.Compendium.Search;

public sealed record QuickSearchItemDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    [Description("Collection of the record, equal to its route segment: spells, monsters, items, classes, races, backgrounds, feats, conditions, books, adventures.")]
    public required string Category { get; init; }

    public required string Source { get; init; }

    [Description("Short label for the result, e.g. the school of a spell or the challenge rating of a monster.")]
    public string? Badge { get; init; }

    [Description("English name of a translated record.")]
    public string? Snippet { get; init; }

    [Description("Language of the record: cs or en.")]
    public required string Language { get; init; }
}

public sealed class QuickSearchQuery
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 50;

    [Description("Search text (diacritics and case are ignored; also matches the English name).")]
    [DocumentedAsRequired]
    public string? Q { get; set; }

    [Description("Maximum number of results (1-50, default 10).")]
    public int? Limit { get; set; }

    [Description("Content language: cs or en. Defaults to the server setting.")]
    [DocumentedValues(CompendiumLanguage.Czech, CompendiumLanguage.English)]
    public string? Language { get; set; }
}

public sealed class QuickSearchQueryValidator : AbstractValidator<QuickSearchQuery>
{
    public QuickSearchQueryValidator()
    {
        RuleFor(query => query.Q).NotEmpty().MaximumLength(CompendiumQuery.MaxSearchLength);
        RuleFor(query => query.Limit).InclusiveBetween(1, QuickSearchQuery.MaxLimit);
        RuleFor(query => query.Language)
            .Must(CompendiumLanguage.IsSupported)
            .WithMessage($"'language' must be one of: {string.Join(", ", CompendiumLanguage.All)}.")
            .When(query => query.Language is not null);
    }
}

public sealed class QuickSearch(CompendiumReader reader)
{
    public async Task<IReadOnlyList<QuickSearchItemDto>> SearchAsync(QuickSearchQuery query, CancellationToken cancellationToken) =>
        await Build(query).ToListAsync(cancellationToken);

    internal IQueryable<QuickSearchItemDto> Build(QuickSearchQuery query)
    {
        var term = query.Q!.Trim();
        var escaped = CompendiumReader.EscapeLike(term);
        var contains = "%" + escaped + "%";
        var prefix = escaped + "%";
        var language = reader.ResolveLanguage(query.Language);
        var index = reader.Db.CompendiumSearch.AsNoTracking().Where(entry => entry.OwnerUserId == null);

        var entries = language == CompendiumLanguage.English
            ? index.Where(entry => entry.Language == CompendiumLanguage.English)
            : index.Where(entry => entry.Language == language
                || (entry.Language == CompendiumLanguage.English
                    && !reader.Db.CompendiumSearch.Any(translation =>
                        translation.Category == entry.Category && translation.Key == entry.Key && translation.Language == language)));

        return entries
            .Where(entry =>
                EF.Functions.Like(Lower(Unaccent(entry.Name))!, Lower(Unaccent(contains))!, @"\")
                || EF.Functions.Like(Lower(Unaccent(entry.OriginalName))!, Lower(Unaccent(contains))!, @"\"))
            .OrderByDescending(entry =>
                EF.Functions.Like(Lower(Unaccent(entry.Name))!, Lower(Unaccent(prefix))!, @"\")
                || EF.Functions.Like(Lower(Unaccent(entry.OriginalName))!, Lower(Unaccent(prefix))!, @"\"))
            .ThenByDescending(entry => Similarity(Lower(Unaccent(entry.Name)), Lower(Unaccent(term))))
            .ThenBy(entry => entry.Name)
            .ThenBy(entry => entry.Id)
            .Take(query.Limit ?? QuickSearchQuery.DefaultLimit)
            .Select(entry => new QuickSearchItemDto
            {
                Id = entry.Id,
                Name = entry.Name,
                Category = entry.Category,
                Source = entry.Source,
                Badge = entry.Badge,
                Snippet = entry.OriginalName,
                Language = entry.Language,
            });
    }
}

[Route(Prefix + "search")]
[Tags("Search")]
public sealed class SearchController(QuickSearch search) : CompendiumController
{
    [HttpGet(Name = "quickSearch")]
    [EndpointSummary("Quick search across all compendium collections")]
    [ProducesResponseType<IReadOnlyList<QuickSearchItemDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public Task<IReadOnlyList<QuickSearchItemDto>> Search([FromQuery] QuickSearchQuery query, CancellationToken cancellationToken) =>
        search.SearchAsync(query, cancellationToken);
}
