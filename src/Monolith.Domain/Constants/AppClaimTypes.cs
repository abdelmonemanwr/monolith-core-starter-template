namespace Monolith.Domain.Constants;

/// <summary>
/// Claim names written into and read from access tokens. Short JWT names on purpose (no WS-Federation URIs), so
/// the issuer (Infrastructure) and the validator/policies (Api) can never drift apart.
/// </summary>
public static class AppClaimTypes
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string Permission = "permission";
    public const string TenantId = "tenant_id";
    public const string TokenId = "jti";
}
