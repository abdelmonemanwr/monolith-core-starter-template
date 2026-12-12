using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Auth;
using Monolith.Domain.Results;

namespace Monolith.Infrastructure.Security;

/// <summary>
/// Placeholder <see cref="IUserDirectory"/> seeded from <c>Auth:Dev:Users</c> (user-secrets). Replace with the persistence-backed
/// directory; the handlers and token flow do not change. With no seeds configured nobody can sign in.
/// </summary>
internal sealed class InMemoryUserDirectory : IUserDirectory
{
    private sealed record Entry(UserIdentity Identity, string PasswordHash);

    private readonly Dictionary<string, Entry> _byEmail = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Entry> _byId = new(StringComparer.Ordinal);
    private readonly IPasswordHasher _hasher;

    // Verified against when the email is unknown, so "no such user" costs the same time as "wrong password".
    private readonly string _dummyHash;

    public InMemoryUserDirectory(IOptions<DevUsersSettings> options, IPasswordHasher hasher)
    {
        _hasher = hasher;
        _dummyHash = hasher.Hash(Guid.NewGuid().ToString("N"));

        foreach (var seed in options.Value.Users)
        {
            // Fail fast on a half-filled secret instead of silently creating an unusable (or passwordless) account.
            if (string.IsNullOrWhiteSpace(seed.Email) || string.IsNullOrWhiteSpace(seed.Password))
                throw new InvalidOperationException("Each Auth:Dev:Users entry needs both Email and Password.");

            var email = seed.Email.Trim();
            var entry = new Entry(new UserIdentity(StableId(email), email, seed.Roles, seed.Permissions), hasher.Hash(seed.Password));
            _byEmail[email] = entry;
            _byId[entry.Identity.Id] = entry;
        }
    }

    public Task<Result<UserIdentity>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken)
    {
        _byEmail.TryGetValue(email.Trim(), out var entry);

        var passwordMatches = _hasher.Verify(password, entry?.PasswordHash ?? _dummyHash);

        return Task.FromResult(entry is not null && passwordMatches
            ? Result.Success(entry.Identity)
            : Result.Failure<UserIdentity>(AuthErrors.InvalidCredentials));
    }

    public Task<UserIdentity?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        Task.FromResult<UserIdentity?>(_byId.TryGetValue(userId, out var entry) ? entry.Identity : null);

    public Task<Result<UserIdentity>> ResolveExternalAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        // Link by email only when the provider verified it; an unverified email would let anyone claim another person's account.
        var linked = identity is { EmailVerified: true, Email: not null } && _byEmail.TryGetValue(identity.Email, out var entry)
            ? entry.Identity
            : null;

        return Task.FromResult(linked is null
            ? Result.Failure<UserIdentity>(AuthErrors.ExternalAccountNotLinked)
            : Result.Success<UserIdentity>(linked));
    }

    // Stable across restarts so access tokens issued before a restart keep resolving to the same user.
    private static string StableId(string email) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(email.ToLowerInvariant())).AsSpan(0, 16)).ToString("D");
}
