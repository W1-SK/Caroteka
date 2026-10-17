using System.ComponentModel;
using Caroteka.Api.Infrastructure.Paging;
using Caroteka.Api.Infrastructure.OpenApi;
using Caroteka.Domain.Compendium;
using FluentValidation;

namespace Caroteka.Api.Features.Compendium;

public abstract class CompendiumQuery : PageQuery
{
    public const int MaxSearchLength = 100;
    public const int MaxFilterLength = 50;

    [Description("Text search in the name (diacritics and case are ignored; also matches the English name).")]
    public string? Search { get; set; }

    [Description("Source book code, e.g. PHB.")]
    public string? Source { get; set; }

    [Description("Content language: cs or en. Defaults to the server setting. Records without a translation are returned in English.")]
    [DocumentedValues(CompendiumLanguage.Czech, CompendiumLanguage.English)]
    public string? Language { get; set; }
}

public abstract class CompendiumQueryValidator<TQuery> : AbstractValidator<TQuery>
    where TQuery : CompendiumQuery
{
    protected CompendiumQueryValidator(params string[] sortFields)
    {
        Include(new PageQueryValidator());

        RuleFor(query => query.Search).MaximumLength(CompendiumQuery.MaxSearchLength);
        RuleFor(query => query.Source).MaximumLength(CompendiumEntry.SourceMaxLength);

        RuleFor(query => query.Language)
            .Must(CompendiumLanguage.IsSupported)
            .WithMessage($"'language' must be one of: {string.Join(", ", CompendiumLanguage.All)}.")
            .When(query => query.Language is not null);

        string[] allowed = ["name", "source", .. sortFields];
        RuleFor(query => query.SortBy)
            .Must(sortBy => allowed.Contains(sortBy, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"'sortBy' must be one of: {string.Join(", ", allowed)}.")
            .When(query => query.SortBy is not null);
    }

    protected void FilterToken(System.Linq.Expressions.Expression<Func<TQuery, string?>> filter) =>
        RuleFor(filter).MaximumLength(CompendiumQuery.MaxFilterLength);
}
