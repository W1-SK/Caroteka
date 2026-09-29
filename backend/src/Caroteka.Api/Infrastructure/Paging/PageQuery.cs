using System.ComponentModel;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Caroteka.Api.Infrastructure.Paging;

public enum SortOrder
{
    Asc,
    Desc,
}

public class PageQuery
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxPage = 1_000_000;

    [Description("Page number, starting at 1.")]
    public int? Page { get; set; }

    [Description("Items per page (1-100, default 20).")]
    public int? PageSize { get; set; }

    [Description("Field to sort by.")]
    public string? SortBy { get; set; }

    [Description("Sort direction: asc or desc.")]
    public string? SortDirection { get; set; }

    [Description("Alias of sortDirection.")]
    public string? SortOrder { get; set; }

    // Clamped as a second line of defence in case a query reaches a handler unvalidated.
    [BindNever]
    public int ResolvedPage => Math.Clamp(Page ?? 1, 1, MaxPage);

    [BindNever]
    public int ResolvedPageSize => Math.Clamp(PageSize ?? DefaultPageSize, 1, MaxPageSize);

    [BindNever]
    public SortOrder ResolvedSortOrder =>
        string.Equals(SortDirection ?? SortOrder, "desc", StringComparison.OrdinalIgnoreCase)
            ? Paging.SortOrder.Desc
            : Paging.SortOrder.Asc;

    [BindNever]
    public int Skip => (ResolvedPage - 1) * ResolvedPageSize;
}
