using Caroteka.Api.Infrastructure.Paging;

namespace Caroteka.Tests.Unit.Paging;

public class PagedResultTests
{
    [Theory]
    [InlineData(1, 20, 0, 0, false, false)]
    [InlineData(1, 20, 20, 1, false, false)]
    [InlineData(1, 20, 21, 2, true, false)]
    [InlineData(2, 20, 21, 2, false, true)]
    [InlineData(5, 20, 21, 2, false, true)]
    public void Computes_navigation(int page, int pageSize, int totalCount, int totalPages, bool hasNext, bool hasPrevious)
    {
        var result = new PagedResult<string>([], page, pageSize, totalCount);

        result.TotalPages.ShouldBe(totalPages);
        result.HasNextPage.ShouldBe(hasNext);
        result.HasPreviousPage.ShouldBe(hasPrevious);
    }

    [Fact]
    public void Create_takes_page_and_size_from_query()
    {
        var result = PagedResult.Create<string>(["a"], new PageQuery { Page = 2, PageSize = 5 }, 6);

        result.Page.ShouldBe(2);
        result.PageSize.ShouldBe(5);
        result.TotalPages.ShouldBe(2);
    }
}
