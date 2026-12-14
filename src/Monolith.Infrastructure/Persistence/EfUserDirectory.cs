using Microsoft.EntityFrameworkCore;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Features.Auth;
using Monolith.Domain.Results;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Persistence;

/// <summary>
/// Database-backed <see cref="IUserDirectory"/>; same observable behavior as the Part 3 placeholder (no account
/// enumeration, equal timing for unknown user / wrong password, verified-email-only external linking).
/// </summary>
internal sealed class EfUserDirectory(AppDbContext db, IPasswordHasher hasher) : IUserDirectory
{
    // PBKDF2 is expensive, so the decoy hash is built once per process, not per request.
    private static string? _dummyHash;

    public async Task<Result<UserIdentity>> ValidateCredentialsAsync(
        string email, string password, CancellationToken cancellationToken)
    {
        var normalized = User.NormalizeEmail(email);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.NormalizedEmail == normalized, cancellationToken);

        // Always verify something, so "no such user" costs the same as "wrong password".
        _dummyHash ??= hasher.Hash(Guid.NewGuid().ToString("N"));
        var passwordMatches = hasher.Verify(password, user?.PasswordHash ?? _dummyHash);

        return user is { IsActive: true } && passwordMatches
            ? Result.Success(ToIdentity(user))
            : Result.Failure<UserIdentity>(AuthErrors.InvalidCredentials);
    }

    public async Task<UserIdentity?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(userId, out var id)) return null;

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id && u.IsActive, cancellationToken);
        return user is null ? null : ToIdentity(user);
    }

    public async Task<Result<UserIdentity>> ResolveExternalAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        // Link by email only when the provider verified it; an unverified email would let anyone claim another account.
        if (identity is not { EmailVerified: true, Email: not null })
            return Result.Failure<UserIdentity>(AuthErrors.ExternalAccountNotLinked);

        var normalized = User.NormalizeEmail(identity.Email);
        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalized && u.IsActive, cancellationToken);

        return user is null
            ? Result.Failure<UserIdentity>(AuthErrors.ExternalAccountNotLinked)
            : Result.Success(ToIdentity(user));
    }

    private static UserIdentity ToIdentity(User user) =>
        new(user.Id.ToString("D"), user.Email, user.Roles, user.Permissions);
}
