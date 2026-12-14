using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Idempotency;

/// <summary>
/// Marker: the command must run at most once per <c>Idempotency-Key</c>. The idempotency behavior then requires a key,
/// replays the stored outcome for a retry, and rejects the same key with a different payload.
/// Opt-in on purpose: queries and naturally idempotent commands pay nothing.
/// </summary>
public interface IIdempotentCommand;

/// <summary>
/// The caller-supplied key, without Application knowing about HTTP. Scoped; a non-HTTP host (jobs) provides its own.
/// </summary>
public interface IIdempotencyContext
{
    /// <summary>Null when the caller sent none.</summary>
    string? Key { get; }

    /// <summary>Called when a stored outcome is returned instead of executing, so the host can tell the client (header).</summary>
    void MarkReplayed();
}

public static class IdempotencyKeyRules
{
    public const int KeyMaxLength = 128;

    /// <summary>Scope = user + request name; longer scopes are hashed so they always fit the store's key columns.</summary>
    public const int ScopeMaxLength = 192;

    public const string AnonymousScope = "anonymous";

    /// <summary>Allow-list (UUIDs, ULIDs, "order-42:pay" all pass): the key is stored and logged, so no free text.</summary>
    public static bool IsValid(string? key) =>
        !string.IsNullOrEmpty(key)
        && key.Length <= KeyMaxLength
        && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');
}

public static class IdempotencyErrors
{
    public static readonly Error KeyRequired =
        Error.Validation(ErrorCodes.Idempotency.KeyRequired, "The Idempotency-Key header is required for this operation.");

    public static readonly Error KeyInvalid =
        Error.Validation(ErrorCodes.Idempotency.KeyInvalid, "The Idempotency-Key is invalid (max 128 characters: letters, digits, '-', '_', '.', ':').");

    public static readonly Error PayloadMismatch =
        Error.Validation(ErrorCodes.Idempotency.PayloadMismatch, "This Idempotency-Key was already used with a different request.");

    /// <summary>The first attempt is still running (or crashed and its lock has not expired yet). Retry shortly.</summary>
    public static readonly Error RequestInProgress =
        Error.Conflict(ErrorCodes.Idempotency.RequestInProgress, "A request with this Idempotency-Key is still being processed.");
}
