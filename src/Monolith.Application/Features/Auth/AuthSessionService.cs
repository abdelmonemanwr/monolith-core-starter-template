using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Results;
using Monolith.Domain.Security;

namespace Monolith.Application.Features.Auth;

/// <summary>
/// The one place that issues and rotates sessions (login, external login and refresh all go through it), so the
/// rotation/reuse-detection rules cannot diverge between entry points.
/// </summary>
/// <remarks>
/// Rotation: every refresh retires the presented token and issues a new one in the same family. A retired token
/// being presented again means either theft or a lost response; we cannot tell which, so the whole family is revoked
/// (the safe choice). A client that retries a refresh after a network timeout is signed out: the cost of this policy.
/// </remarks>
public sealed class AuthSessionService(
    IAccessTokenService accessTokens,
    ISecureTokenGenerator tokenGenerator,
    IRefreshTokenStore store,
    IUserDirectory users,
    IDateTimeProvider clock,
    IOptions<RefreshTokenSettings> options)
{
    public async Task<AuthTokens> StartSessionAsync(UserIdentity user, CancellationToken cancellationToken) =>
        (await IssueAsync(user, Guid.CreateVersion7(), cancellationToken)).Tokens;

    public async Task<Result<AuthTokens>> RotateAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var existing = await store.FindByHashAsync(tokenGenerator.Hash(refreshToken), cancellationToken);

        if (existing is null)
            return AuthErrors.InvalidRefreshToken;

        if (existing.IsRevoked)
        {
            await store.RevokeFamilyAsync(existing.FamilyId, now, cancellationToken);
            return AuthErrors.RefreshTokenReused;
        }

        if (existing.IsExpired(now))
            return AuthErrors.InvalidRefreshToken;

        // Re-read the user so role/permission changes and deletions apply at the next refresh, not at refresh-token expiry.
        var user = await users.FindByIdAsync(existing.UserId, cancellationToken);
        if (user is null)
        {
            await store.RevokeFamilyAsync(existing.FamilyId, now, cancellationToken);
            return AuthErrors.InvalidRefreshToken;
        }

        var (tokens, newTokenId) = await IssueAsync(user, existing.FamilyId, cancellationToken);

        // Compare-and-set: of two concurrent refreshes with the same token exactly one wins; the loser is treated as
        // reuse, and revoking the family also kills the token the loser just minted.
        if (!await store.TryRevokeAsync(existing.Id, now, newTokenId, cancellationToken))
        {
            await store.RevokeFamilyAsync(existing.FamilyId, now, cancellationToken);
            return AuthErrors.RefreshTokenReused;
        }

        return tokens;
    }

    /// <summary>Logout. Idempotent and silent for unknown tokens: the caller learns nothing about which tokens exist.</summary>
    public async Task<Result> RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var existing = await store.FindByHashAsync(tokenGenerator.Hash(refreshToken), cancellationToken);
        if (existing is not null)
            await store.RevokeFamilyAsync(existing.FamilyId, clock.UtcNow, cancellationToken);

        return Result.Success();
    }

    private async Task<(AuthTokens Tokens, Guid RefreshTokenId)> IssueAsync(
        UserIdentity user, Guid familyId, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var access = accessTokens.Issue(user);
        var secret = tokenGenerator.Generate();
        var expiresAt = now.AddDays(options.Value.LifetimeDays);

        var token = RefreshToken.Issue(Guid.CreateVersion7(), user.Id, familyId, secret.Hash, now, expiresAt);
        await store.AddAsync(token, cancellationToken);

        return (new AuthTokens(access.Value, access.ExpiresAtUtc, secret.Value, expiresAt), token.Id);
    }
}
