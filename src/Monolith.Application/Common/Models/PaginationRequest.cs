using Monolith.Application.Common.Constants;

namespace Monolith.Application.Common.Models;

/// <summary>
/// Paging input shared by list queries. Out-of-range values are clamped rather than rejected: a client asking for
/// page 0 or size 10,000 gets a sane page instead of an error, and the server never trusts caller-supplied limits.
/// </summary>
public sealed class PaginationRequest
{
    private int _pageNumber = PaginationDefaults.FirstPage;
    private int _pageSize = PaginationDefaults.DefaultPageSize;

    public int PageNumber
    {
        get => _pageNumber;
        init => _pageNumber = Math.Clamp(value, PaginationDefaults.FirstPage, PaginationDefaults.MaxPageNumber);
    }

    public int PageSize
    {
        get => _pageSize;
        init => _pageSize = Math.Clamp(value, 1, PaginationDefaults.MaxPageSize);
    }

    /// <summary>Rows to skip. Cannot overflow thanks to the clamps above.</summary>
    public int Skip => (PageNumber - 1) * PageSize;
}
