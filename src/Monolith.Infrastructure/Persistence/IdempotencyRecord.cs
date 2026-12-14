namespace Monolith.Infrastructure.Persistence;

/// <summary>Persistence row behind <c>IIdempotencyStore</c>. Key = (Scope, Key). Not a domain concept, so it lives here.</summary>
public sealed class IdempotencyRecord
{
    public string Scope { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Until this instant an unfinished attempt blocks retries; afterwards it may be taken over.</summary>
    public DateTime LockedUntilUtc { get; set; }

    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Null while the first attempt is running.</summary>
    public DateTime? CompletedAtUtc { get; set; }

    public string? ResponseJson { get; set; }
}
