using Monolith.Domain.Common;
using Monolith.Domain.Time;

namespace Monolith.Domain.Security;

/// <summary>
/// Server-side record of an issued refresh token. Only the SHA-256 hash is stored, so a leaked table cannot be
/// replayed. Tokens form a <see cref="FamilyId">family</see> (one login session): every rotation stays in the family,
/// which lets reuse of an old token revoke the whole session.
/// </summary>
public sealed class RefreshToken : Entity<Guid>
{
    /// <summary>For ORM materialization only.</summary>
    private RefreshToken() { }

    private RefreshToken(Guid id) : base(id) { }

    public string UserId { get; private set; } = string.Empty;

    public Guid FamilyId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    /// <summary>The token that superseded this one on rotation; null when revoked by logout/reuse detection.</summary>
    public Guid? ReplacedByTokenId { get; private set; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;

    public bool IsActive(DateTime nowUtc) => !IsRevoked && !IsExpired(nowUtc);

    public static RefreshToken Issue(
        Guid id, string userId, Guid familyId, string tokenHash, DateTime nowUtc, DateTime expiresAtUtc)
    {
        UtcDateTime.EnsureUtc(nowUtc, nameof(nowUtc));
        UtcDateTime.EnsureUtc(expiresAtUtc, nameof(expiresAtUtc));
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        if (expiresAtUtc <= nowUtc)
            throw new ArgumentException("A refresh token must expire after it is issued.", nameof(expiresAtUtc));

        return new RefreshToken(id)
        {
            UserId = userId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAtUtc = nowUtc,
            ExpiresAtUtc = expiresAtUtc
        };
    }

    /// <returns>True when this call revoked it; false when it was already revoked (first revocation wins).</returns>
    public bool Revoke(DateTime nowUtc, Guid? replacedByTokenId = null)
    {
        if (IsRevoked) return false;

        RevokedAtUtc = UtcDateTime.EnsureUtc(nowUtc, nameof(nowUtc));
        ReplacedByTokenId = replacedByTokenId;
        return true;
    }
}
