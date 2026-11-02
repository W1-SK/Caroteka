using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Conditions;

public sealed record ConditionDto : CompendiumEntryDto
{
    public required string ConditionType { get; init; }

    internal static readonly Expression<Func<Condition, ConditionDto>> Projection = condition => new ConditionDto
    {
        Id = condition.Id,
        Key = condition.Key,
        Language = condition.Language,
        Name = condition.Name,
        OriginalName = condition.OriginalName,
        Source = condition.Source,
        Page = condition.Page,
        DataJson = condition.DataJson,
        ConditionType = condition.ConditionType,
    };
}

public sealed class ConditionQuery : CompendiumQuery
{
    [Description("Kind as a filter token: condition, disease or status.")]
    public string? Type { get; set; }
}

public sealed class ConditionQueryValidator : CompendiumQueryValidator<ConditionQuery>
{
    public ConditionQueryValidator()
        : base("type") =>
        FilterToken(query => query.Type);
}

public sealed class ConditionQueries(CompendiumReader reader)
{
    public Task<PagedResult<ConditionDto>> ListAsync(ConditionQuery query, CancellationToken cancellationToken)
    {
        var conditions = CompendiumReader.ApplyCommonFilters(reader.Localized<Condition>(query.Language), query);

        if (CompendiumReader.Token(query.Type) is { } type)
        {
            conditions = conditions.Where(condition => condition.ConditionTypeToken == type);
        }

        var order = query.ResolvedSortOrder;
        var sorted = string.Equals(query.SortBy, "type", StringComparison.OrdinalIgnoreCase)
            ? CompendiumReader.ThenByName(CompendiumReader.OrderBy(conditions, condition => condition.ConditionType, order), order)
            : CompendiumReader.SortByNameOrSource(conditions, query);

        return CompendiumReader.PageAsync(sorted, query, ConditionDto.Projection, cancellationToken);
    }

    public Task<ConditionDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, ConditionDto.Projection, "Condition", cancellationToken);
}

[Route(Prefix + "conditions")]
[Tags("Conditions")]
public sealed class ConditionsController(ConditionQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<ConditionDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getConditions")]
    [EndpointSummary("List conditions and diseases")]
    public Task<PagedResult<ConditionDto>> List([FromQuery] ConditionQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getConditionById")]
    [EndpointSummary("Condition detail")]
    [ProducesResponseType<ConditionDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ConditionDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
