using System.ComponentModel;
using System.Linq.Expressions;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Domain.Compendium;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Caroteka.Api.Features.Compendium.Classes;

public sealed record ClassDto : CompendiumEntryDto
{
    [Description("Hit die, e.g. d8.")]
    public required string HitDie { get; init; }

    public required string PrimaryAbility { get; init; }

    public required string SavingThrows { get; init; }

    public string? SpellcastingAbility { get; init; }

    internal static readonly Expression<Func<CharacterClass, ClassDto>> Projection = characterClass => new ClassDto
    {
        Id = characterClass.Id,
        Key = characterClass.Key,
        Language = characterClass.Language,
        Name = characterClass.Name,
        OriginalName = characterClass.OriginalName,
        Source = characterClass.Source,
        Page = characterClass.Page,
        DataJson = characterClass.DataJson,
        HitDie = characterClass.HitDie,
        PrimaryAbility = characterClass.PrimaryAbility,
        SavingThrows = characterClass.SavingThrowsDisplay,
        SpellcastingAbility = characterClass.SpellcastingAbility,
    };
}

public sealed class ClassQuery : CompendiumQuery
{
    [Description("Hit die, e.g. d8 or 8.")]
    public string? HitDie { get; set; }

    [Description("Ability name contained in the primary ability, e.g. Strength.")]
    public string? PrimaryAbility { get; set; }
}

public sealed class ClassQueryValidator : CompendiumQueryValidator<ClassQuery>
{
    public ClassQueryValidator()
    {
        RuleFor(query => query.HitDie)
            .Matches("^[dD]?[0-9]{1,2}$")
            .WithMessage("'hitDie' must look like d8 or 8.")
            .When(query => query.HitDie is not null);
        FilterToken(query => query.PrimaryAbility);
    }
}

public sealed class ClassQueries(CompendiumReader reader)
{
    public Task<PagedResult<ClassDto>> ListAsync(ClassQuery query, CancellationToken cancellationToken)
    {
        var classes = CompendiumReader.ApplyCommonFilters(reader.Localized<CharacterClass>(query.Language), query);

        if (!string.IsNullOrWhiteSpace(query.HitDie))
        {
            var hitDie = "d" + query.HitDie.Trim().TrimStart('d', 'D');
            classes = classes.Where(characterClass => characterClass.HitDie == hitDie);
        }

        if (!string.IsNullOrWhiteSpace(query.PrimaryAbility))
        {
            var ability = "%" + CompendiumReader.EscapeLike(query.PrimaryAbility.Trim()) + "%";
            classes = classes.Where(characterClass => EF.Functions.ILike(characterClass.PrimaryAbility, ability, @"\"));
        }

        return CompendiumReader.PageAsync(CompendiumReader.SortByNameOrSource(classes, query), query, ClassDto.Projection, cancellationToken);
    }

    public Task<ClassDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, ClassDto.Projection, "Class", cancellationToken);
}

[Route(Prefix + "classes")]
[Tags("Classes")]
public sealed class ClassesController(ClassQueries queries) : CompendiumController
{
    [ProducesResponseType<PagedResult<ClassDto>>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [HttpGet(Name = "getClasses")]
    [EndpointSummary("List classes")]
    public Task<PagedResult<ClassDto>> List([FromQuery] ClassQuery query, CancellationToken cancellationToken) =>
        queries.ListAsync(query, cancellationToken);

    [HttpGet("{id:guid}", Name = "getClassById")]
    [EndpointSummary("Class detail")]
    [ProducesResponseType<ClassDto>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public Task<ClassDto> Get(Guid id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
