using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Backgrounds;

public sealed record BackgroundDto : CompendiumEntryDto
{
    public string? SkillProficiencies { get; init; }

    public string? ToolProficiencies { get; init; }

    public string? Languages { get; init; }

    internal static readonly Expression<Func<Background, BackgroundDto>> Projection = background => new BackgroundDto
    {
        Id = background.Id,
        Key = background.Key,
        Language = background.Language,
        Name = background.Name,
        OriginalName = background.OriginalName,
        Source = background.Source,
        Page = background.Page,
        DataJson = background.DataJson,
        SkillProficiencies = background.SkillProficiencies,
        ToolProficiencies = background.ToolProficiencies,
        Languages = background.Languages,
    };
}

public sealed class BackgroundQuery : CompendiumQuery;

public sealed class BackgroundQueryValidator : CompendiumQueryValidator<BackgroundQuery>;

public sealed class BackgroundQueries(CompendiumReader reader)
{
    public Task<PagedResult<BackgroundDto>> ListAsync(BackgroundQuery query, CancellationToken cancellationToken)
    {
        var backgrounds = CompendiumReader.ApplyCommonFilters(reader.Localized<Background>(query.Language), query);
        return CompendiumReader.PageAsync(CompendiumReader.SortByNameOrSource(backgrounds, query), query, BackgroundDto.Projection, cancellationToken);
    }

    public Task<BackgroundDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, BackgroundDto.Projection, "Background", cancellationToken);
}

[Route(Prefix + "backgrounds")]
[Tags("Backgrounds")]
public sealed class BackgroundsController(BackgroundQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<BackgroundDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getBackgrounds")]
    [EndpointSummary("List backgrounds")]
    public Task<PagedResult<BackgroundDto>> List([FromQuery] BackgroundQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getBackgroundById")]
    [EndpointSummary("Background detail")]
    [ProducesResponseType<BackgroundDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<BackgroundDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
