using Monolith.Domain.Security;

namespace Monolith.Application.Abstractions.Security;

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

/// <summary>A freshly generated opaque token: the raw value goes to the client once, only the hash is stored.</summary>
public sealed record SecureToken(string Value, string Hash);

public interface IAccessTokenService
{
    AccessToken Issue(UserIdentity user);
}

public interface ISecureTokenGenerator
{
    SecureToken Generate();

    /// <summary>Deterministic hash used to look a presented token up. Safe to be fast: tokens are high-entropy random, not passwords.</summary>
    string Hash(string token);
}

/// <summary>Slow, salted password hashing (not interchangeable with <see cref="ISecureTokenGenerator.Hash"/>).</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

/// <summary>
/// Refresh-token persistence port. The two mutating operations are atomic compare-and-set by contract
/// (SQL: <c>UPDATE ... WHERE RevokedAtUtc IS NULL</c>), because rotation races are exactly what reuse detection must survive.
/// </summary>
public interface IRefreshTokenStore
{
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken);

    Task<RefreshToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <returns>True only for the single caller that actually revoked it; false if it was already revoked (a concurrent refresh won).</returns>
    Task<bool> TryRevokeAsync(Guid tokenId, DateTime nowUtc, Guid? replacedByTokenId, CancellationToken cancellationToken);

    /// <summary>Revokes every still-active token of a session (logout, reuse detected).</summary>
    Task RevokeFamilyAsync(Guid familyId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Housekeeping for the background-jobs part. Returns the number of rows removed.</summary>
    Task<int> PurgeExpiredAsync(DateTime expiredBeforeUtc, CancellationToken cancellationToken);
}
