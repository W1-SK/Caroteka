using Caroteka.Api.Infrastructure.Paging;

namespace Caroteka.Tests.Unit.Paging;

public class PageQueryValidatorTests
{
    private readonly PageQueryValidator _validator = new();

    [Fact]
    public void Empty_query_is_valid_and_uses_defaults()
    {
        var query = new PageQuery();

        _validator.Validate(query).IsValid.ShouldBeTrue();
        query.ResolvedPage.ShouldBe(1);
        query.ResolvedPageSize.ShouldBe(PageQuery.DefaultPageSize);
        query.ResolvedSortOrder.ShouldBe(SortOrder.Asc);
        query.Skip.ShouldBe(0);
    }

    [Fact]
    public void Page_size_alone_is_valid()
    {
        var query = new PageQuery { PageSize = 50, Page = 3 };

        _validator.Validate(query).IsValid.ShouldBeTrue();
        query.ResolvedPageSize.ShouldBe(50);
        query.Skip.ShouldBe(100);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(PageQuery.MaxPage + 1)]
    public void Rejects_page_out_of_range(int page)
    {
        Invalid(new PageQuery { Page = page }).ShouldContain(nameof(PageQuery.Page));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void Rejects_page_size_out_of_range(int pageSize)
    {
        Invalid(new PageQuery { PageSize = pageSize }).ShouldContain(nameof(PageQuery.PageSize));
    }

    [Theory]
    [InlineData(0, 0, 1, 1)]
    [InlineData(-5, 500, 1, PageQuery.MaxPageSize)]
    [InlineData(int.MaxValue, int.MaxValue, PageQuery.MaxPage, PageQuery.MaxPageSize)]
    public void Resolved_values_are_clamped_even_without_validation(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        var query = new PageQuery { Page = page, PageSize = pageSize };

        query.ResolvedPage.ShouldBe(expectedPage);
        query.ResolvedPageSize.ShouldBe(expectedPageSize);
        query.Skip.ShouldBeGreaterThanOrEqualTo(0);
    }

    [Theory]
    [InlineData("desc", null, SortOrder.Desc)]
    [InlineData("DESC", null, SortOrder.Desc)]
    [InlineData(null, "desc", SortOrder.Desc)]
    [InlineData(null, "asc", SortOrder.Asc)]
    [InlineData("asc", "ASC", SortOrder.Asc)]
    public void Sort_direction_and_its_alias_are_valid_alone_or_when_equal(string? sortDirection, string? sortOrder, SortOrder expected)
    {
        var query = new PageQuery { SortDirection = sortDirection, SortOrder = sortOrder };

        _validator.Validate(query).IsValid.ShouldBeTrue();
        query.ResolvedSortOrder.ShouldBe(expected);
    }

    [Fact]
    public void Rejects_conflicting_sort_direction_and_sort_order()
    {
        Invalid(new PageQuery { SortDirection = "asc", SortOrder = "desc" }).ShouldContain(nameof(PageQuery.SortOrder));
    }

    [Fact]
    public void Rejects_unknown_sort_direction()
    {
        Invalid(new PageQuery { SortDirection = "random" }).ShouldContain(nameof(PageQuery.SortDirection));
        Invalid(new PageQuery { SortOrder = "up" }).ShouldContain(nameof(PageQuery.SortOrder));
    }

    [Theory]
    [InlineData("name; DROP TABLE spells")]
    [InlineData("1name")]
    public void Rejects_suspicious_sort_field(string sortBy)
    {
        Invalid(new PageQuery { SortBy = sortBy }).ShouldContain(nameof(PageQuery.SortBy));
    }

    private string[] Invalid(PageQuery query)
    {
        var result = _validator.Validate(query);
        result.IsValid.ShouldBeFalse();
        return result.Errors.Select(error => error.PropertyName).Distinct().ToArray();
    }
}
