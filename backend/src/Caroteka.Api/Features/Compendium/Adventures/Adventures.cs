using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Adventures;

public sealed record AdventureDto : CompendiumEntryDto
{
    public required string Code { get; init; }

    public string? Storyline { get; init; }

    public int? MinLevel { get; init; }

    public int? MaxLevel { get; init; }

    public DateOnly? Published { get; init; }

    public string? Author { get; init; }

    internal static readonly Expression<Func<Adventure, AdventureDto>> Projection = adventure => new AdventureDto
    {
        Id = adventure.Id,
        Key = adventure.Key,
        Language = adventure.Language,
        Name = adventure.Name,
        OriginalName = adventure.OriginalName,
        Source = adventure.Source,
        Page = adventure.Page,
        DataJson = adventure.DataJson,
        Code = adventure.Code,
        Storyline = adventure.Storyline,
        MinLevel = adventure.MinLevel,
        MaxLevel = adventure.MaxLevel,
        Published = adventure.Published,
        Author = adventure.Author,
    };
}

public sealed class AdventureQuery : CompendiumQuery
{
    [Description("Only adventures that still cover this character level or higher.")]
    public int? MinLevel { get; set; }

    [Description("Only adventures that start at this character level or lower.")]
    public int? MaxLevel { get; set; }
}

public sealed class AdventureQueryValidator : CompendiumQueryValidator<AdventureQuery>
{
    public AdventureQueryValidator()
        : base("published", "level")
    {
        RuleFor(query => query.MinLevel).InclusiveBetween(1, 20);
        RuleFor(query => query.MaxLevel).InclusiveBetween(1, 20);
        RuleFor(query => query.MaxLevel)
            .GreaterThanOrEqualTo(query => query.MinLevel)
            .When(query => query.MinLevel is not null && query.MaxLevel is not null)
            .WithMessage("'maxLevel' must not be lower than 'minLevel'.");
    }
}

public sealed class AdventureQueries(CompendiumReader reader)
{
    public Task<PagedResult<AdventureDto>> ListAsync(AdventureQuery query, CancellationToken cancellationToken)
    {
        var adventures = CompendiumReader.ApplyCommonFilters(reader.Localized<Adventure>(query.Language), query);

        // Level ranges overlap the requested range; adventures without a known range are excluded.
        if (query.MinLevel is { } minLevel)
        {
            adventures = adventures.Where(adventure => adventure.MaxLevel >= minLevel);
        }

        if (query.MaxLevel is { } maxLevel)
        {
            adventures = adventures.Where(adventure => adventure.MinLevel <= maxLevel);
        }

        var order = query.ResolvedSortOrder;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "published" => CompendiumReader.ThenByName(
                CompendiumReader.ThenBy(adventures.OrderBy(adventure => adventure.Published == null), adventure => adventure.Published, order), order),
            "level" => CompendiumReader.ThenByName(
                CompendiumReader.ThenBy(adventures.OrderBy(adventure => adventure.MinLevel == null), adventure => adventure.MinLevel, order), order),
            _ => CompendiumReader.SortByNameOrSource(adventures, query),
        };

        return CompendiumReader.PageAsync(sorted, query, AdventureDto.Projection, cancellationToken);
    }

    public Task<AdventureDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, AdventureDto.Projection, "Adventure", cancellationToken);
}

[Route(Prefix + "adventures")]
[Tags("Adventures")]
public sealed class AdventuresController(AdventureQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<AdventureDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getAdventures")]
    [EndpointSummary("List adventures")]
    public Task<PagedResult<AdventureDto>> List([FromQuery] AdventureQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getAdventureById")]
    [EndpointSummary("Adventure detail")]
    [ProducesResponseType<AdventureDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<AdventureDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
