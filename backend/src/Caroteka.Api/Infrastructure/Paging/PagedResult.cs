namespace Caroteka.Api.Infrastructure.Paging;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasNextPage => Page < TotalPages;

    public bool HasPreviousPage => Page > 1;
}

public static class PagedResult
{
    public static PagedResult<T> Create<T>(IReadOnlyList<T> items, PageQuery query, int totalCount) =>
        new(items, query.ResolvedPage, query.ResolvedPageSize, totalCount);
}
