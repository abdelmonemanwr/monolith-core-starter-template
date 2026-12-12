using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Monolith.Api.Authorization;
using Monolith.Api.Constants;
using Monolith.Application.Abstractions.Security;
using Monolith.Domain.Constants;

namespace Monolith.UnitTests.Api;

public class AuthorizationTests
{
    private sealed record OwnedDocument(string OwnerId) : IOwnedResource;

    private static AuthorizationHandlerContext Context(IAuthorizationRequirement requirement, object? resource, params Claim[] claims) =>
        new([requirement], new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), resource);

    [Fact]
    public async Task Permission_handler_succeeds_only_with_the_claim()
    {
        var requirement = new PermissionRequirement(Permissions.Media.Upload);
        var handler = new PermissionAuthorizationHandler();

        var granted = Context(requirement, null, new Claim(AppClaimTypes.Permission, Permissions.Media.Upload));
        var denied = Context(requirement, null, new Claim(AppClaimTypes.Permission, "other.permission"));

        await handler.HandleAsync(granted);
        await handler.HandleAsync(denied);

        Assert.True(granted.HasSucceeded);
        Assert.False(denied.HasSucceeded);
    }

    [Fact]
    public async Task Policy_provider_builds_permission_policies_and_defers_for_other_names()
    {
        var provider = new PermissionPolicyProvider(Options.Create(new AuthorizationOptions()));

        var policy = await provider.GetPolicyAsync(AuthPolicies.PermissionPrefix + Permissions.Media.Upload);

        Assert.NotNull(policy);
        Assert.Contains(policy.Requirements, r => r is PermissionRequirement { Permission: Permissions.Media.Upload });
        Assert.Null(await provider.GetPolicyAsync("NoSuchPolicy"));
    }

    [Theory]
    [InlineData("user-1", Roles.User, true)]   // owner
    [InlineData("user-2", Roles.Admin, true)]  // admin, not owner
    [InlineData("user-2", Roles.User, false)]  // someone else
    public async Task Owner_or_admin_handler(string subject, string role, bool expected)
    {
        var requirement = new OwnerOrAdminRequirement();
        var context = Context(requirement, new OwnedDocument("user-1"),
            new Claim(AppClaimTypes.Subject, subject), new Claim(AppClaimTypes.Role, role));

        await new OwnerOrAdminHandler().HandleAsync(context);

        Assert.Equal(expected, context.HasSucceeded);
    }

    [Fact]
    public async Task Owner_or_admin_handler_ignores_other_resource_types()
    {
        var requirement = new OwnerOrAdminRequirement();
        var context = Context(requirement, new object(), new Claim(AppClaimTypes.Role, Roles.Admin));

        await new OwnerOrAdminHandler().HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }
}
