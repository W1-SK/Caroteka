using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Monsters;

public sealed record MonsterDto : CompendiumEntryDto
{
    public required string Size { get; init; }

    public required string Type { get; init; }

    public required string Alignment { get; init; }

    public required int ArmorClass { get; init; }

    public required int HitPoints { get; init; }

    public required string HitPointsFormula { get; init; }

    public required string Speed { get; init; }

    [Description("Numeric challenge rating; null for creatures without one (challengeRatingString is then \"—\").")]
    public decimal? ChallengeRating { get; init; }

    public required string ChallengeRatingString { get; init; }

    public required int Strength { get; init; }

    public required int Dexterity { get; init; }

    public required int Constitution { get; init; }

    public required int Intelligence { get; init; }

    public required int Wisdom { get; init; }

    public required int Charisma { get; init; }

    public string? Senses { get; init; }

    public string? Languages { get; init; }

    internal static readonly Expression<Func<Monster, MonsterDto>> Projection = monster => new MonsterDto
    {
        Id = monster.Id,
        Key = monster.Key,
        Language = monster.Language,
        Name = monster.Name,
        OriginalName = monster.OriginalName,
        Source = monster.Source,
        Page = monster.Page,
        DataJson = monster.DataJson,
        Size = monster.Size,
        Type = monster.Type,
        Alignment = monster.Alignment,
        ArmorClass = monster.ArmorClass,
        HitPoints = monster.HitPoints,
        HitPointsFormula = monster.HitPointsFormula,
        Speed = monster.Speed,
        ChallengeRating = monster.ChallengeRating,
        ChallengeRatingString = monster.ChallengeRatingDisplay,
        Strength = monster.Strength,
        Dexterity = monster.Dexterity,
        Constitution = monster.Constitution,
        Intelligence = monster.Intelligence,
        Wisdom = monster.Wisdom,
        Charisma = monster.Charisma,
        Senses = monster.Senses,
        Languages = monster.Languages,
    };
}

public sealed class MonsterQuery : CompendiumQuery
{
    [Description("Minimum challenge rating, e.g. 0.25. Creatures without a challenge rating are excluded.")]
    public decimal? MinCr { get; set; }

    [Description("Maximum challenge rating. Creatures without a challenge rating are excluded.")]
    public decimal? MaxCr { get; set; }

    [Description("Creature type as a filter token, e.g. undead (see /search/filters).")]
    public string? Type { get; set; }

    [Description("Size as a filter token, e.g. large.")]
    public string? Size { get; set; }

    [Description("Alignment as a filter token, e.g. chaotic evil.")]
    public string? Alignment { get; set; }
}

public sealed class MonsterQueryValidator : CompendiumQueryValidator<MonsterQuery>
{
    public MonsterQueryValidator()
        : base("cr", "ac", "hp")
    {
        RuleFor(query => query.MinCr).InclusiveBetween(0, Monster.MaxChallengeRating);
        RuleFor(query => query.MaxCr).InclusiveBetween(0, Monster.MaxChallengeRating);
        RuleFor(query => query.MaxCr)
            .GreaterThanOrEqualTo(query => query.MinCr)
            .When(query => query.MinCr is not null && query.MaxCr is not null)
            .WithMessage("'maxCr' must not be lower than 'minCr'.");
        FilterToken(query => query.Type);
        FilterToken(query => query.Size);
        FilterToken(query => query.Alignment);
    }
}

public sealed class MonsterQueries(CompendiumReader reader)
{
    public Task<PagedResult<MonsterDto>> ListAsync(MonsterQuery query, CancellationToken cancellationToken)
    {
        var monsters = CompendiumReader.ApplyCommonFilters(reader.Localized<Monster>(query.Language), query);

        if (query.MinCr is { } minCr)
        {
            monsters = monsters.Where(monster => monster.ChallengeRating >= minCr);
        }

        if (query.MaxCr is { } maxCr)
        {
            monsters = monsters.Where(monster => monster.ChallengeRating <= maxCr);
        }

        if (CompendiumReader.Token(query.Type) is { } type)
        {
            monsters = monsters.Where(monster => monster.TypeToken == type);
        }

        if (CompendiumReader.Token(query.Size) is { } size)
        {
            monsters = monsters.Where(monster => monster.SizeToken == size);
        }

        if (CompendiumReader.Token(query.Alignment) is { } alignment)
        {
            monsters = monsters.Where(monster => monster.AlignmentToken == alignment);
        }

        var order = query.ResolvedSortOrder;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            // Unrated creatures go last in both directions instead of PostgreSQL's NULLS FIRST for DESC.
            "cr" => CompendiumReader.ThenByName(
                CompendiumReader.ThenBy(monsters.OrderBy(monster => monster.ChallengeRating == null), monster => monster.ChallengeRating, order),
                order),
            "ac" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(monsters, monster => monster.ArmorClass, order), order),
            "hp" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(monsters, monster => monster.HitPoints, order), order),
            _ => CompendiumReader.SortByNameOrSource(monsters, query),
        };

        return CompendiumReader.PageAsync(sorted, query, MonsterDto.Projection, cancellationToken);
    }

    public Task<MonsterDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, MonsterDto.Projection, "Monster", cancellationToken);
}

[Route(Prefix + "monsters")]
[Tags("Monsters")]
public sealed class MonstersController(MonsterQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<MonsterDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getMonsters")]
    [EndpointSummary("List and search monsters")]
    public Task<PagedResult<MonsterDto>> List([FromQuery] MonsterQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getMonsterById")]
    [EndpointSummary("Monster detail")]
    [ProducesResponseType<MonsterDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<MonsterDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
