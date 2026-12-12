using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Monolith.Api.Constants;
using Monolith.Domain.Constants;

namespace Monolith.Api.Authorization;

/// <summary>Declares the permission an endpoint needs: <c>[HasPermission(Permissions.Media.Upload)]</c>.</summary>
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(AuthPolicies.PermissionPrefix + permission);

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>Succeeds when the token carries the permission claim. Never fails explicitly, so other handlers may still grant access.</summary>
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (context.User.HasClaim(AppClaimTypes.Permission, requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}

/// <summary>
/// Builds a policy on demand for any <c>Permission:{name}</c>, so adding a permission is a constant plus an attribute,
/// with no policy registration. Names come only from attributes in code, never from requests, so the set is finite.
/// </summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(AuthPolicies.PermissionPrefix, StringComparison.Ordinal))
        {
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName[AuthPolicies.PermissionPrefix.Length..]))
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}
