namespace Monolith.Application.Abstractions.Idempotency;

public enum IdempotencyBeginStatus
{
    /// <summary>The caller now owns the key and must run the handler, then <c>CompleteAsync</c> or <c>ReleaseAsync</c>.</summary>
    Started = 1,
    /// <summary>A previous attempt finished; <see cref="IdempotencyBeginResult.ResponseJson"/> holds its outcome.</summary>
    Completed = 2,
    /// <summary>Another attempt holds a live lock.</summary>
    InProgress = 3,
    /// <summary>Key exists but the request fingerprint differs.</summary>
    PayloadMismatch = 4
}

/// <param name="Scope">Isolates keys per user and request type, so two users (or endpoints) can reuse the same key text.</param>
/// <param name="Key">The caller-supplied <c>Idempotency-Key</c> (already validated against <c>IdempotencyKeyRules</c>).</param>
/// <param name="RequestHash">Fingerprint of the payload; the same key must always come with the same hash.</param>
/// <param name="NowUtc">Instant of the call (from <c>IDateTimeProvider</c>; stores never read the clock).</param>
/// <param name="LockedUntilUtc">When an unfinished attempt is considered crashed and may be taken over.</param>
/// <param name="ExpiresAtUtc">When the record may be deleted and the key reused.</param>
public sealed record IdempotencyBeginRequest(
    string Scope, string Key, string RequestHash, DateTime NowUtc, DateTime LockedUntilUtc, DateTime ExpiresAtUtc);

public sealed record IdempotencyBeginResult(IdempotencyBeginStatus Status, string? ResponseJson = null);

/// <summary>
/// Retry-safety storage. <see cref="TryBeginAsync"/> MUST be atomic across processes (SQL: unique (Scope, Key) +
/// insert; stale-lock takeover is a compare-and-set update), because two concurrent retries racing is the whole point.
/// </summary>
public interface IIdempotencyStore
{
    Task<IdempotencyBeginResult> TryBeginAsync(IdempotencyBeginRequest request, CancellationToken cancellationToken);

    /// <summary>Stores the outcome so later retries replay it.</summary>
    Task CompleteAsync(string scope, string key, string responseJson, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Drops an unfinished attempt so the client can retry with the same key (failure/exception path).</summary>
    Task ReleaseAsync(string scope, string key, CancellationToken cancellationToken);

    /// <summary>Housekeeping for the background-jobs part. Returns the number of rows removed.</summary>
    Task<int> PurgeExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken);
}
