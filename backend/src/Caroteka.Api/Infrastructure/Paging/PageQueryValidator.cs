using FluentValidation;

namespace Caroteka.Api.Infrastructure.Paging;

public sealed class PageQueryValidator : AbstractValidator<PageQuery>
{
    private static readonly string[] SortOrders = ["asc", "desc"];

    public PageQueryValidator()
    {
        RuleFor(query => query.Page)
            .InclusiveBetween(1, PageQuery.MaxPage);

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, PageQuery.MaxPageSize);

        RuleFor(query => query.SortBy)
            .MaximumLength(64)
            .Matches("^[A-Za-z][A-Za-z0-9_.]*$")
            .When(query => query.SortBy is not null);

        RuleFor(query => query.SortDirection)
            .Must(BeKnownSortOrder)
            .WithMessage("'sortDirection' must be 'asc' or 'desc'.")
            .When(query => query.SortDirection is not null);

        RuleFor(query => query.SortOrder)
            .Must(BeKnownSortOrder)
            .WithMessage("'sortOrder' must be 'asc' or 'desc'.")
            .When(query => query.SortOrder is not null);

        RuleFor(query => query.SortOrder)
            .Must((query, order) => string.Equals(query.SortDirection, order, StringComparison.OrdinalIgnoreCase))
            .When(query => query.SortOrder is not null && query.SortDirection is not null)
            .WithMessage("'sortOrder' is an alias of 'sortDirection'; send only one of them.");
    }

    private static bool BeKnownSortOrder(string? value) =>
        SortOrders.Contains(value, StringComparer.OrdinalIgnoreCase);
}
