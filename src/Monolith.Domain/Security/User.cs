using Monolith.Domain.Common;

namespace Monolith.Domain.Security;

/// <summary>
/// Local account. Holds the password HASH only (never the password). Roles/permissions are stored on the user and
/// re-read on every refresh (see <c>AuthSessionService</c>), so changing them takes effect at the next refresh.
/// </summary>
public sealed class User : AuditableEntity<Guid>
{
    /// <summary>Roles/permissions are persisted as a delimited string, so the delimiter must not occur in a name.</summary>
    public const char ListDelimiter = ',';

    /// <summary>For ORM materialization only.</summary>
    private User() { }

    private User(Guid id) : base(id) { }

    public string Email { get; private set; } = string.Empty;

    /// <summary>Upper-invariant email used for lookups and the unique index, so "A@x.com" and "a@x.com" are one account.</summary>
    public string NormalizedEmail { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    /// <summary>Inactive users cannot sign in or refresh; the row is kept for audit/ownership of existing data.</summary>
    public bool IsActive { get; private set; }

    public IReadOnlyList<string> Roles { get; private set; } = [];

    public IReadOnlyList<string> Permissions { get; private set; } = [];

    public static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    public static User Create(
        Guid id, string email, string passwordHash, IEnumerable<string> roles, IEnumerable<string> permissions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);

        var roleList = Clean(roles, nameof(roles));
        var permissionList = Clean(permissions, nameof(permissions));
        var trimmed = email.Trim();

        return new User(id)
        {
            Email = trimmed,
            NormalizedEmail = NormalizeEmail(trimmed),
            PasswordHash = passwordHash,
            IsActive = true,
            Roles = roleList,
            Permissions = permissionList
        };
    }

    public void Deactivate() => IsActive = false;

    public void ChangePasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }

    private static string[] Clean(IEnumerable<string> values, string paramName)
    {
        var list = values.Distinct(StringComparer.Ordinal).ToArray();
        if (list.Any(v => string.IsNullOrWhiteSpace(v) || v.Contains(ListDelimiter)))
            throw new ArgumentException($"Names must be non-empty and must not contain '{ListDelimiter}'.", paramName);
        return list;
    }
}
