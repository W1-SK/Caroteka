using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Compendium.Feats;

public sealed record FeatDto : CompendiumEntryDto
{
    public string? Category { get; init; }

    public string? Prerequisite { get; init; }

    internal static readonly Expression<Func<Feat, FeatDto>> Projection = feat => new FeatDto
    {
        Id = feat.Id,
        Key = feat.Key,
        Language = feat.Language,
        Name = feat.Name,
        OriginalName = feat.OriginalName,
        Source = feat.Source,
        Page = feat.Page,
        DataJson = feat.DataJson,
        Category = feat.Category,
        Prerequisite = feat.Prerequisite,
    };
}

public sealed class FeatQuery : CompendiumQuery
{
    [Description("Feat category, e.g. General.")]
    public string? Category { get; set; }
}

public sealed class FeatQueryValidator : CompendiumQueryValidator<FeatQuery>
{
    public FeatQueryValidator() => FilterToken(query => query.Category);
}

public sealed class FeatQueries(CompendiumReader reader)
{
    public Task<PagedResult<FeatDto>> ListAsync(FeatQuery query, CancellationToken cancellationToken)
    {
        var feats = CompendiumReader.ApplyCommonFilters(reader.Localized<Feat>(query.Language), query);

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = CompendiumReader.EscapeLike(query.Category.Trim());
            feats = feats.Where(feat => EF.Functions.ILike(feat.Category!, category, @"\"));
        }

        return CompendiumReader.PageAsync(CompendiumReader.SortByNameOrSource(feats, query), query, FeatDto.Projection, cancellationToken);
    }

    public Task<FeatDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, FeatDto.Projection, "Feat", cancellationToken);
}

[Route(Prefix + "feats")]
[Tags("Feats")]
public sealed class FeatsController(FeatQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<FeatDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getFeats")]
    [EndpointSummary("List feats")]
    public Task<PagedResult<FeatDto>> List([FromQuery] FeatQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getFeatById")]
    [EndpointSummary("Feat detail")]
    [ProducesResponseType<FeatDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<FeatDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
