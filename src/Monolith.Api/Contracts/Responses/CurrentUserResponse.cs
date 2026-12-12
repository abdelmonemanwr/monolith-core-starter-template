namespace Monolith.Api.Contracts.Responses;

/// <summary>What the access token says about the caller (read from claims, no database hit).</summary>
public sealed record CurrentUserResponse(
    string? UserId, string? Email, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
