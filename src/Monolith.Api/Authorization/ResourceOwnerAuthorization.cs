using Microsoft.AspNetCore.Authorization;
using Monolith.Application.Abstractions.Security;
using Monolith.Domain.Constants;

namespace Monolith.Api.Authorization;

public sealed class OwnerOrAdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Resource-based rule: the caller owns the resource or is an admin. Needs the loaded resource, so it runs through
/// <c>IAuthorizationService.AuthorizeAsync(User, resource, AuthPolicies.ResourceOwnerOrAdmin)</c> inside the endpoint,
/// after the resource has been fetched, not as an attribute.
/// </summary>
public sealed class OwnerOrAdminHandler : AuthorizationHandler<OwnerOrAdminRequirement, IOwnedResource>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OwnerOrAdminRequirement requirement, IOwnedResource resource)
    {
        var userId = context.User.FindFirst(AppClaimTypes.Subject)?.Value;

        var isOwner = userId is not null && string.Equals(userId, resource.OwnerId, StringComparison.Ordinal);
        var isAdmin = context.User.HasClaim(AppClaimTypes.Role, Roles.Admin);

        if (isOwner || isAdmin)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
