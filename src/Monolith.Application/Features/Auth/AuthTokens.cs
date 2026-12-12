namespace Monolith.Application.Features.Auth;

/// <summary>Result of login/refresh. The raw refresh token appears here exactly once; only its hash is stored.</summary>
public sealed record AuthTokens(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc);
