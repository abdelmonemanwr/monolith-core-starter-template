using Monolith.Application.Abstractions.Idempotency;

namespace Monolith.Infrastructure.Idempotency;

/// <summary>
/// Used when <c>Persistence:Provider</c> is InMemory (tests, quick demos). Same semantics as the EF store, but
/// state is per process and lost on restart, so it gives no protection across instances or restarts.
/// </summary>
internal sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private sealed class Entry
    {
        public required string RequestHash { get; init; }
        public DateTime LockedUntilUtc { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        public string? ResponseJson { get; set; }
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<(string Scope, string Key), Entry> _entries = [];

    public Task<IdempotencyBeginResult> TryBeginAsync(IdempotencyBeginRequest request, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var id = (request.Scope, request.Key);

            if (_entries.TryGetValue(id, out var existing) && existing.ExpiresAtUtc <= request.NowUtc)
            {
                _entries.Remove(id);
                existing = null;
            }

            if (existing is null)
            {
                _entries[id] = new Entry
                {
                    RequestHash = request.RequestHash,
                    LockedUntilUtc = request.LockedUntilUtc,
                    ExpiresAtUtc = request.ExpiresAtUtc
                };
                return Result(IdempotencyBeginStatus.Started);
            }

            if (existing.RequestHash != request.RequestHash)
                return Result(IdempotencyBeginStatus.PayloadMismatch);

            if (existing.CompletedAtUtc is not null)
                return Result(IdempotencyBeginStatus.Completed, existing.ResponseJson);

            if (existing.LockedUntilUtc > request.NowUtc)
                return Result(IdempotencyBeginStatus.InProgress);

            existing.LockedUntilUtc = request.LockedUntilUtc; // stale lock takeover
            existing.ExpiresAtUtc = request.ExpiresAtUtc;
            return Result(IdempotencyBeginStatus.Started);
        }
    }

    public Task CompleteAsync(string scope, string key, string responseJson, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue((scope, key), out var entry))
            {
                entry.CompletedAtUtc = nowUtc;
                entry.ResponseJson = responseJson;
            }
        }

        return Task.CompletedTask;
    }

    public Task ReleaseAsync(string scope, string key, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue((scope, key), out var entry) && entry.CompletedAtUtc is null)
                _entries.Remove((scope, key));
        }

        return Task.CompletedTask;
    }

    public Task<int> PurgeExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var expired = _entries.Where(p => p.Value.ExpiresAtUtc <= nowUtc).Select(p => p.Key).ToList();
            foreach (var id in expired) _entries.Remove(id);
            return Task.FromResult(expired.Count);
        }
    }

    private static Task<IdempotencyBeginResult> Result(IdempotencyBeginStatus status, string? json = null) =>
        Task.FromResult(new IdempotencyBeginResult(status, json));
}
