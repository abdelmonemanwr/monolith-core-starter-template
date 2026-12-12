using Monolith.Application.Abstractions.Security;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Security;

/// <summary>
/// Placeholder store: tokens vanish on restart and it does not scale out. It exists so the auth flow is complete and
/// testable before the persistence part; replace it with an EF Core/SQL implementation of <see cref="IRefreshTokenStore"/>.
/// One lock keeps the compare-and-set operations atomic, matching the contract a database implementation must honour.
/// </summary>
internal sealed class InMemoryRefreshTokenStore : IRefreshTokenStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, RefreshToken> _byId = [];
    private readonly Dictionary<string, Guid> _idByHash = new(StringComparer.Ordinal);

    public Task AddAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _byId[token.Id] = token;
            _idByHash[token.TokenHash] = token.Id;
        }

        return Task.CompletedTask;
    }

    public Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult<RefreshToken?>(_idByHash.TryGetValue(tokenHash, out var id) ? _byId[id] : null);
        }
    }

    public Task<bool> TryRevokeAsync(Guid tokenId, DateTime nowUtc, Guid? replacedByTokenId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_byId.TryGetValue(tokenId, out var token) && token.Revoke(nowUtc, replacedByTokenId));
        }
    }

    public Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            foreach (var token in _byId.Values.Where(t => t.FamilyId == familyId))
                token.Revoke(nowUtc);
        }

        return Task.CompletedTask;
    }

    public Task<int> PurgeExpiredAsync(DateTime expiredBeforeUtc, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var expired = _byId.Values.Where(t => t.ExpiresAtUtc < expiredBeforeUtc).ToList();
            foreach (var token in expired)
            {
                _byId.Remove(token.Id);
                _idByHash.Remove(token.TokenHash);
            }

            return Task.FromResult(expired.Count);
        }
    }
}
