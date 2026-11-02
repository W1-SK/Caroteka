using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Races;

public sealed record RaceDto : CompendiumEntryDto
{
    public required string Size { get; init; }

    public required string Speed { get; init; }

    public string? AbilityBonuses { get; init; }

    internal static readonly Expression<Func<Race, RaceDto>> Projection = race => new RaceDto
    {
        Id = race.Id,
        Key = race.Key,
        Language = race.Language,
        Name = race.Name,
        OriginalName = race.OriginalName,
        Source = race.Source,
        Page = race.Page,
        DataJson = race.DataJson,
        Size = race.Size,
        Speed = race.Speed,
        AbilityBonuses = race.AbilityBonuses,
    };
}

public sealed class RaceQuery : CompendiumQuery
{
    [Description("Size as a filter token, e.g. medium.")]
    public string? Size { get; set; }
}

public sealed class RaceQueryValidator : CompendiumQueryValidator<RaceQuery>
{
    public RaceQueryValidator() => FilterToken(query => query.Size);
}

public sealed class RaceQueries(CompendiumReader reader)
{
    public Task<PagedResult<RaceDto>> ListAsync(RaceQuery query, CancellationToken cancellationToken)
    {
        var races = CompendiumReader.ApplyCommonFilters(reader.Localized<Race>(query.Language), query);

        if (CompendiumReader.Token(query.Size) is { } size)
        {
            races = races.Where(race => race.SizeToken == size);
        }

        return CompendiumReader.PageAsync(CompendiumReader.SortByNameOrSource(races, query), query, RaceDto.Projection, cancellationToken);
    }

    public Task<RaceDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, RaceDto.Projection, "Race", cancellationToken);
}

[Route(Prefix + "races")]
[Tags("Races")]
public sealed class RacesController(RaceQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<RaceDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getRaces")]
    [EndpointSummary("List races")]
    public Task<PagedResult<RaceDto>> List([FromQuery] RaceQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getRaceById")]
    [EndpointSummary("Race detail")]
    [ProducesResponseType<RaceDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<RaceDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
