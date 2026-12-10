namespace Monolith.Application.Abstractions.Context;

/// <summary>
/// Ambient facts about the current operation for logging/auditing, without Application knowing about HTTP.
/// Background jobs (later part) provide their own implementation.
/// </summary>
public interface IRequestContext
{
    string CorrelationId { get; }

    /// <summary>Null for anonymous callers.</summary>
    string? UserId { get; }

    /// <summary>Null when the tenant concept is unused (single-tenant template default).</summary>
    string? TenantId { get; }
}
