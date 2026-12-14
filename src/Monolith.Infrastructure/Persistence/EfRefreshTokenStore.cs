using Microsoft.EntityFrameworkCore;
using Monolith.Application.Abstractions.Security;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Persistence;

/// <summary>
/// EF Core <see cref="IRefreshTokenStore"/>. The two mutating operations are single set-based UPDATEs guarded by
/// <c>RevokedAtUtc IS NULL</c>: the database decides the winner of a refresh race, not an in-process read-then-write.
/// </summary>
internal sealed class EfRefreshTokenStore(AppDbContext db) : IRefreshTokenStore
{
    public async Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync(cancellationToken);
    }

    // AsNoTracking: callers never mutate the entity (revocation is an UPDATE below), and a tracked copy would go stale.
    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public async Task<bool> TryRevokeAsync(
        Guid tokenId, DateTime nowUtc, Guid? replacedByTokenId, CancellationToken cancellationToken)
    {
        var rows = await db.RefreshTokens
            .Where(t => t.Id == tokenId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(t => t.RevokedAtUtc, (DateTime?)nowUtc)
                      .SetProperty(t => t.ReplacedByTokenId, replacedByTokenId),
                cancellationToken);

        return rows == 1;
    }

    public async Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken) =>
        await db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, (DateTime?)nowUtc), cancellationToken);

    public Task<int> PurgeExpiredAsync(DateTime expiredBeforeUtc, CancellationToken cancellationToken) =>
        db.RefreshTokens.Where(t => t.ExpiresAtUtc < expiredBeforeUtc).ExecuteDeleteAsync(cancellationToken);
}
