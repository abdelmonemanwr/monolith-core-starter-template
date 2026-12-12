using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Monolith.Api.Authorization;
using Monolith.Api.Constants;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Constants;

namespace Monolith.Api.Extensions;

public static class SecurityServiceCollectionExtensions
{
    /// <summary>
    /// JWT bearer authentication + authorization. Secure by default: the fallback policy requires an authenticated user
    /// for every endpoint without its own authorization metadata, so a forgotten attribute fails closed.
    /// Public endpoints opt out with <c>[AllowAnonymous]</c> / <c>.AllowAnonymous()</c>.
    /// </summary>
    public static IServiceCollection AddApiSecurity(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configured through options so the key comes from the validated JwtSettings (same instance the issuer uses).
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>(ConfigureBearer);

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthPolicies.AdminOnly, policy => policy.RequireAuthenticatedUser().RequireRole(Roles.Admin))
            .AddPolicy(AuthPolicies.ResourceOwnerOrAdmin, policy => policy.RequireAuthenticatedUser().AddRequirements(new OwnerOrAdminRequirement()));

        // Registered after AddAuthorization, so this replaces the default provider (last registration wins).
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddSingleton<IAuthorizationHandler, OwnerOrAdminHandler>();

        return services;
    }

    /// <summary>Raises the multipart limit to the same ceiling as <c>[RequestSizeLimit]</c> (the framework default is 128 MB).</summary>
    public static IServiceCollection AddApiStorage(this IServiceCollection services)
    {
        services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = StorageLimits.MaxRequestBodyBytes);
        return services;
    }

    private static void ConfigureBearer(JwtBearerOptions options, IOptions<JwtSettings> jwt)
    {
        var settings = jwt.Value;

        // Keep claim names exactly as issued ("sub", "role"); the default maps them to long WS-Federation URIs.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            ValidAudience = settings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(settings.GetSigningKeyBytes()),

            // Pin the algorithm: blocks algorithm-substitution attacks (e.g. "none", or switching to an unexpected family).
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(settings.ClockSkewSeconds),

            NameClaimType = AppClaimTypes.Subject,
            RoleClaimType = AppClaimTypes.Role
        };
    }
}
