using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Security;

/// <summary>The authenticated subject as the token layer needs it. Roles/permissions are re-read on every refresh, so revocations take effect.</summary>
public sealed record UserIdentity(
    string Id,
    string Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

/// <summary>What a third-party provider (OAuth/OIDC/SSO) vouches for.</summary>
/// <param name="Provider">Lower-case provider name (<see cref="IExternalIdentityProvider.Name"/>).</param>
/// <param name="Subject">The provider's stable user id; the only safe key for account linking (emails can change).</param>
/// <param name="Email">Email asserted by the provider; null when the provider did not release one.</param>
/// <param name="EmailVerified">Whether the provider confirmed the email; unverified emails must never link accounts.</param>
/// <param name="DisplayName">Optional name for display or provisioning; never used for identity or linking.</param>
public sealed record ExternalIdentity(
    string Provider,
    string Subject,
    string? Email,
    bool EmailVerified,
    string? DisplayName = null);

/// <summary>
/// Port to wherever users live. The template ships an in-memory placeholder; the persistence part replaces it
/// (e.g. EF Core + the password hasher) without touching handlers.
/// </summary>
public interface IUserDirectory
{
    /// <summary>Wrong email and wrong password must return the same failure (no account enumeration).</summary>
    Task<Result<UserIdentity>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken);

    /// <returns>Null when the user no longer exists (e.g. deleted since the refresh token was issued).</returns>
    Task<UserIdentity?> FindByIdAsync(string userId, CancellationToken cancellationToken);

    /// <summary>Maps a provider identity to a local user (link or provision). Failure means "no local account may sign in".</summary>
    Task<Result<UserIdentity>> ResolveExternalAsync(ExternalIdentity identity, CancellationToken cancellationToken);
}

/// <summary>
/// Extension point for third-party sign-in. Implement one class per provider (Google, Microsoft, a corporate SSO...)
/// and register it as <c>IExternalIdentityProvider</c>; the external-login command finds it by <see cref="Name"/>.
/// </summary>
public interface IExternalIdentityProvider
{
    /// <summary>Lower-case route-safe name, e.g. <c>google</c>.</summary>
    string Name { get; }

    /// <summary>
    /// Verifies a provider credential (ID token or authorization code) and returns the identity it asserts.
    /// Implementations must validate signature, issuer, audience and expiry themselves; failures are values, not exceptions.
    /// </summary>
    Task<Result<ExternalIdentity>> AuthenticateAsync(string credential, CancellationToken cancellationToken);
}

/// <summary>Implemented by DTOs/read models that have an owner, so resource-based authorization can check ownership.</summary>
public interface IOwnedResource
{
    string OwnerId { get; }
}
