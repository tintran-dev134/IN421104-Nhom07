namespace StockHub.Application.Common.Pagination;

/// <summary>
/// Kết quả phân trang chuẩn dùng chung cho mọi module trong hệ thống.
/// </summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; }
    public int PageNumber { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;

    public PagedResult(IReadOnlyList<T> items, int totalCount, int pageNumber, int pageSize)
    {
        Items = items ?? throw new ArgumentNullException(nameof(items));
        TotalCount = totalCount < 0 ? 0 : totalCount;
        PageNumber = pageNumber < 1 ? PaginationQuery.DefaultPageNumber : pageNumber;
        PageSize = pageSize < 1
            ? PaginationQuery.DefaultPageSize
            : Math.Min(pageSize, PaginationQuery.MaxPageSize);
    }

    public static PagedResult<T> Create(
        IReadOnlyList<T> items,
        int totalCount,
        int pageNumber,
        int pageSize)
        => new(items, totalCount, pageNumber, pageSize);

    public static PagedResult<T> Empty(
        int pageNumber = PaginationQuery.DefaultPageNumber,
        int pageSize = PaginationQuery.DefaultPageSize)
        => new([], 0, pageNumber, pageSize);
}
