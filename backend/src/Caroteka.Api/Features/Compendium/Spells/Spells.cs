using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Caroteka.Api.Features.Compendium.Spells;

public sealed record SpellDto : CompendiumEntryDto
{
    public required int Level { get; init; }

    public required string School { get; init; }

    public required string CastingTime { get; init; }

    public required string Range { get; init; }

    public required string Components { get; init; }

    public required string Duration { get; init; }

    public required string Classes { get; init; }

    public required bool IsRitual { get; init; }

    public required bool RequiresConcentration { get; init; }

    public string? DamageTypes { get; init; }

    public string? SavingThrow { get; init; }

    internal static readonly Expression<Func<Spell, SpellDto>> Projection = spell => new SpellDto
    {
        Id = spell.Id,
        Key = spell.Key,
        Language = spell.Language,
        Name = spell.Name,
        OriginalName = spell.OriginalName,
        Source = spell.Source,
        Page = spell.Page,
        DataJson = spell.DataJson,
        Level = spell.Level,
        School = spell.School,
        CastingTime = spell.CastingTime,
        Range = spell.Range,
        Components = spell.Components,
        Duration = spell.Duration,
        Classes = spell.ClassesDisplay ?? string.Empty,
        IsRitual = spell.IsRitual,
        RequiresConcentration = spell.RequiresConcentration,
        DamageTypes = spell.DamageTypesDisplay,
        SavingThrow = spell.SavingThrowDisplay,
    };
}

public sealed class SpellQuery : CompendiumQuery
{
    [Description("Spell level, 0 = cantrip.")]
    public int? Level { get; set; }

    [Description("School of magic as a filter token, e.g. evocation (see /search/filters).")]
    public string? School { get; set; }

    [Description("Class that has the spell on its list, e.g. wizard.")]
    public string? ClassName { get; set; }

    public bool? IsRitual { get; set; }

    public bool? RequiresConcentration { get; set; }

    [Description("Damage type, e.g. fire.")]
    public string? DamageType { get; set; }
}

public sealed class SpellQueryValidator : CompendiumQueryValidator<SpellQuery>
{
    public SpellQueryValidator()
        : base("level", "school")
    {
        RuleFor(query => query.Level).InclusiveBetween(Spell.MinLevel, Spell.MaxLevel);
        FilterToken(query => query.School);
        FilterToken(query => query.ClassName);
        FilterToken(query => query.DamageType);
    }
}

public sealed class SpellQueries(CompendiumReader reader)
{
    public Task<PagedResult<SpellDto>> ListAsync(SpellQuery query, CancellationToken cancellationToken)
    {
        var spells = Filter(query);
        var order = query.ResolvedSortOrder;
        var sorted = query.SortBy?.ToLowerInvariant() switch
        {
            "level" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(spells, spell => spell.Level, order), order),
            "school" => CompendiumReader.ThenByName(CompendiumReader.OrderBy(spells, spell => spell.School, order), order),
            _ => CompendiumReader.SortByNameOrSource(spells, query),
        };

        return CompendiumReader.PageAsync(sorted, query, SpellDto.Projection, cancellationToken);
    }

    internal IQueryable<Spell> Filter(SpellQuery query)
    {
        var spells = CompendiumReader.ApplyCommonFilters(reader.Localized<Spell>(query.Language), query);

        if (query.Level is { } level)
        {
            spells = spells.Where(spell => spell.Level == level);
        }

        if (CompendiumReader.Token(query.School) is { } school)
        {
            spells = spells.Where(spell => spell.SchoolToken == school);
        }

        // Array containment (@>) instead of "= ANY(...)", which cannot use the GIN index.
        if (CompendiumReader.Token(query.ClassName) is { } className)
        {
            string[] classes = [className];
            spells = spells.Where(spell => classes.All(value => spell.Classes.Contains(value)));
        }

        if (CompendiumReader.Token(query.DamageType) is { } damageType)
        {
            string[] damageTypes = [damageType];
            spells = spells.Where(spell => damageTypes.All(value => spell.DamageTypes.Contains(value)));
        }

        if (query.IsRitual is { } isRitual)
        {
            spells = spells.Where(spell => spell.IsRitual == isRitual);
        }

        if (query.RequiresConcentration is { } concentration)
        {
            spells = spells.Where(spell => spell.RequiresConcentration == concentration);
        }

        return spells;
    }

    public Task<SpellDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, SpellDto.Projection, "Spell", cancellationToken);
}

[Route(Prefix + "spells")]
[Tags("Spells")]
public sealed class SpellsController(SpellQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<SpellDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getSpells")]
    [EndpointSummary("List and search spells")]
    public Task<PagedResult<SpellDto>> List([FromQuery] SpellQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getSpellById")]
    [EndpointSummary("Spell detail")]
    [ProducesResponseType<SpellDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<SpellDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
