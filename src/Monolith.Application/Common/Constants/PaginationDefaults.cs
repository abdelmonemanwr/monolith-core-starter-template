namespace Monolith.Application.Common.Constants;

/// <summary>Single source of truth for paging limits (shared by request clamping and API docs).</summary>
public static class PaginationDefaults
{
    public const int FirstPage = 1;
    public const int DefaultPageSize = 20;

    /// <summary>Upper bound protects the database from "give me everything" requests.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Keeps <c>(page - 1) * size</c> inside <see cref="int"/>, because EF/LINQ <c>Skip</c> takes an int.</summary>
    public const int MaxPageNumber = int.MaxValue / MaxPageSize;
}
