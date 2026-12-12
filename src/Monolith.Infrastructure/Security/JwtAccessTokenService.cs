using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Constants;

namespace Monolith.Infrastructure.Security;

/// <summary>
/// Mints HS256 access tokens. Symmetric signing is the simplest correct choice while one app both issues and validates;
/// switch to an asymmetric key (RS256/ES256 + JWKS) if other services must validate tokens without holding the secret.
/// </summary>
internal sealed class JwtAccessTokenService : IAccessTokenService
{
    private readonly JwtSettings _settings;
    private readonly IDateTimeProvider _clock;
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials;

    public JwtAccessTokenService(IOptions<JwtSettings> options, IDateTimeProvider clock)
    {
        _settings = options.Value;
        _clock = clock;
        _credentials = new SigningCredentials(new SymmetricSecurityKey(_settings.GetSigningKeyBytes()), SecurityAlgorithms.HmacSha256);
    }

    public AccessToken Issue(UserIdentity user)
    {
        var now = _clock.UtcNow;
        var expiresAt = now.AddMinutes(_settings.AccessTokenMinutes);

        List<Claim> claims =
        [
            new(AppClaimTypes.Subject, user.Id),
            new(AppClaimTypes.Email, user.Email),
            // Unique id per token: lets a future deny-list or audit trail refer to one specific token.
            new(AppClaimTypes.TokenId, Guid.NewGuid().ToString("N"))
        ];
        claims.AddRange(user.Roles.Select(role => new Claim(AppClaimTypes.Role, role)));
        claims.AddRange(user.Permissions.Select(permission => new Claim(AppClaimTypes.Permission, permission)));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,
            IssuedAt = now,
            Expires = expiresAt,
            SigningCredentials = _credentials
        };

        return new AccessToken(_handler.CreateToken(descriptor), expiresAt);
    }
}
