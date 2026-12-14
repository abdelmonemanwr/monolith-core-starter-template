using Microsoft.EntityFrameworkCore;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Infrastructure.Persistence;

namespace Monolith.Infrastructure.Idempotency;

/// <summary>
/// EF Core <see cref="IIdempotencyStore"/>. Atomicity comes from the (Scope, Key) primary key: of two concurrent
/// inserts exactly one succeeds. The loser reads the winner's row and answers from it. Provider-agnostic on purpose:
/// any insert failure is re-checked by reading the row, so no SQL-Server-specific error numbers are needed.
/// </summary>
internal sealed class EfIdempotencyStore(AppDbContext db) : IIdempotencyStore
{
    public async Task<IdempotencyBeginResult> TryBeginAsync(IdempotencyBeginRequest request, CancellationToken cancellationToken)
    {
        // An expired record is dead weight that would block key reuse until the purge job runs.
        await db.IdempotencyRecords
            .Where(r => r.Scope == request.Scope && r.Key == request.Key && r.ExpiresAtUtc <= request.NowUtc)
            .ExecuteDeleteAsync(cancellationToken);

        var record = new IdempotencyRecord
        {
            Scope = request.Scope,
            Key = request.Key,
            RequestHash = request.RequestHash,
            CreatedAtUtc = request.NowUtc,
            LockedUntilUtc = request.LockedUntilUtc,
            ExpiresAtUtc = request.ExpiresAtUtc
        };

        db.IdempotencyRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new IdempotencyBeginResult(IdempotencyBeginStatus.Started);
        }
        catch (DbUpdateException)
        {
            // Failed insert stays tracked as Added and would poison the next SaveChanges on this scoped context.
            db.Entry(record).State = EntityState.Detached;

            var existing = await db.IdempotencyRecords.AsNoTracking()
                .FirstOrDefaultAsync(r => r.Scope == request.Scope && r.Key == request.Key, cancellationToken);

            if (existing is null) throw; // not a duplicate key: a real database problem, surface it
            return await ResolveExistingAsync(existing, request, cancellationToken);
        }
    }

    public Task CompleteAsync(string scope, string key, string responseJson, DateTime nowUtc, CancellationToken cancellationToken) =>
        db.IdempotencyRecords
            .Where(r => r.Scope == scope && r.Key == key)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.CompletedAtUtc, (DateTime?)nowUtc)
                      .SetProperty(r => r.ResponseJson, (string?)responseJson),
                cancellationToken);

    public Task ReleaseAsync(string scope, string key, CancellationToken cancellationToken) =>
        db.IdempotencyRecords
            .Where(r => r.Scope == scope && r.Key == key && r.CompletedAtUtc == null)
            .ExecuteDeleteAsync(cancellationToken);

    public Task<int> PurgeExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken) =>
        db.IdempotencyRecords.Where(r => r.ExpiresAtUtc <= nowUtc).ExecuteDeleteAsync(cancellationToken);

    private async Task<IdempotencyBeginResult> ResolveExistingAsync(
        IdempotencyRecord existing, IdempotencyBeginRequest request, CancellationToken cancellationToken)
    {
        if (existing.RequestHash != request.RequestHash)
            return new IdempotencyBeginResult(IdempotencyBeginStatus.PayloadMismatch);

        if (existing.CompletedAtUtc is not null)
            return new IdempotencyBeginResult(IdempotencyBeginStatus.Completed, existing.ResponseJson);

        if (existing.LockedUntilUtc > request.NowUtc)
            return new IdempotencyBeginResult(IdempotencyBeginStatus.InProgress);

        // The first attempt looks crashed (lock expired, never completed). Compare-and-set takeover: if two retries
        // race here, exactly one UPDATE matches the still-expired lock.
        var rows = await db.IdempotencyRecords
            .Where(r => r.Scope == request.Scope && r.Key == request.Key
                        && r.CompletedAtUtc == null && r.LockedUntilUtc <= request.NowUtc)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.LockedUntilUtc, request.LockedUntilUtc)
                      .SetProperty(r => r.ExpiresAtUtc, request.ExpiresAtUtc),
                cancellationToken);

        return new IdempotencyBeginResult(rows == 1 ? IdempotencyBeginStatus.Started : IdempotencyBeginStatus.InProgress);
    }
}
