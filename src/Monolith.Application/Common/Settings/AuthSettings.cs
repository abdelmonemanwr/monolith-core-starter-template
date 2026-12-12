using System.Text;

namespace Monolith.Application.Common.Settings;

/// <summary>Bound from <c>Auth:Jwt</c>. <see cref="SigningKey"/> is a secret: user-secrets / environment / vault, never source control.</summary>
public sealed class JwtSettings
{
    /// <summary>HS256 needs a key at least as long as the hash output (256 bits); shorter keys weaken the MAC.</summary>
    public const int MinSigningKeyBytes = 32;

    private const int MaxAccessTokenMinutes = 60;
    private const int MaxClockSkewSeconds = 300;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Short on purpose: access tokens cannot be revoked, so their lifetime is the revocation delay.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    public int ClockSkewSeconds { get; set; } = 30;

    /// <summary>Single place defining how the key string becomes bytes, so issuer and validator always agree.</summary>
    public byte[] GetSigningKeyBytes() => Encoding.UTF8.GetBytes(SigningKey);

    public static bool IsValid(JwtSettings settings) =>
        !string.IsNullOrWhiteSpace(settings.Issuer)
        && !string.IsNullOrWhiteSpace(settings.Audience)
        && settings.GetSigningKeyBytes().Length >= MinSigningKeyBytes
        && settings.AccessTokenMinutes is > 0 and <= MaxAccessTokenMinutes
        && settings.ClockSkewSeconds is >= 0 and <= MaxClockSkewSeconds;
}

/// <summary>Bound from <c>Auth:RefreshToken</c>.</summary>
public sealed class RefreshTokenSettings
{
    private const int MaxLifetimeDays = 90;

    public int LifetimeDays { get; set; } = 14;

    public static bool IsValid(RefreshTokenSettings settings) => settings.LifetimeDays is > 0 and <= MaxLifetimeDays;
}

/// <summary>
/// Bound from <c>Auth:Dev</c>. Seeds the in-memory user directory until the persistence part provides real users.
/// Supply it through user-secrets in development; production leaves it empty (no one can log in via the placeholder).
/// </summary>
public sealed class DevUsersSettings
{
    // No default entries: the binder appends to collections, so defaults would be duplicated by configuration.
    public DevUserSeed[] Users { get; set; } = [];
}

public sealed class DevUserSeed
{
    public string Email { get; set; } = string.Empty;

    /// <summary>Plain text only because this is a development seed; it is hashed immediately and never stored.</summary>
    public string Password { get; set; } = string.Empty;

    public string[] Roles { get; set; } = [];

    public string[] Permissions { get; set; } = [];
}
