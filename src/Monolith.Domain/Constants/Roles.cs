namespace Monolith.Domain.Constants;

/// <summary>Role names carried in the JWT <c>role</c> claim. Roles are coarse; fine-grained rights are <see cref="Permissions"/>.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
}
