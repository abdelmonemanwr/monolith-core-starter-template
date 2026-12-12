namespace Monolith.Api.Contracts.Requests;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record ExternalLoginRequest(string Credential);
