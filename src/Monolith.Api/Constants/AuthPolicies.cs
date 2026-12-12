namespace Monolith.Api.Constants;

public static class AuthPolicies
{
    public const string AdminOnly = "AdminOnly";

    /// <summary>Resource-based: the caller owns the resource or is an admin. Use with <c>IAuthorizationService.AuthorizeAsync(user, resource, policy)</c>.</summary>
    public const string ResourceOwnerOrAdmin = "ResourceOwnerOrAdmin";

    /// <summary>Prefix of dynamic per-permission policies created by <c>PermissionPolicyProvider</c> (see <c>[HasPermission]</c>).</summary>
    public const string PermissionPrefix = "Permission:";
}
