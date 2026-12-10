namespace Monolith.Application.Common.Models;

/// <summary>A page of items plus the metadata clients need to render pagination.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPreviousPage => PageNumber > 1;

    public bool HasNextPage => PageNumber < TotalPages;

    public static PagedResult<T> Create(IReadOnlyList<T> items, int totalCount, PaginationRequest request) =>
        new(items, request.PageNumber, request.PageSize, totalCount);
}
