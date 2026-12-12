using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Monolith.Api.Constants;
using Monolith.Api.Contracts.Requests;
using Monolith.Api.Contracts.Responses;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Features.Auth;
using Monolith.Application.Features.Auth.Commands.ExternalLogin;
using Monolith.Application.Features.Auth.Commands.Login;
using Monolith.Application.Features.Auth.Commands.RefreshToken;
using Monolith.Application.Features.Auth.Commands.RevokeRefreshToken;
using Monolith.Domain.Constants;

namespace Monolith.Api.Controllers;

/// <summary>
/// Token endpoints. Anonymous by necessity (the caller has no access token yet, or it has expired); they are the
/// natural targets for rate limiting, which the template leaves to the deployment (see the Part 3 README).
/// </summary>
[Route(ApiRoutes.Auth.Controller)]
public sealed class AuthController(
    ICommandHandler<LoginCommand, AuthTokens> loginHandler,
    ICommandHandler<RefreshTokenCommand, AuthTokens> refreshHandler,
    ICommandHandler<RevokeRefreshTokenCommand> revokeHandler,
    ICommandHandler<ExternalLoginCommand, AuthTokens> externalHandler) : ApiControllerBase
{
    [AllowAnonymous]
    [HttpPost(ApiRoutes.Auth.Login)]
    [ProducesResponseType<ApiResponse<AuthTokens>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) =>
        ToActionResult(await loginHandler.HandleAsync(new LoginCommand(request.Email, request.Password), ct));

    [AllowAnonymous]
    [HttpPost(ApiRoutes.Auth.Refresh)]
    [ProducesResponseType<ApiResponse<AuthTokens>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(RefreshTokenRequest request, CancellationToken ct) =>
        ToActionResult(await refreshHandler.HandleAsync(new RefreshTokenCommand(request.RefreshToken), ct));

    [AllowAnonymous]
    [HttpPost(ApiRoutes.Auth.Logout)]
    [ProducesResponseType<ApiResponse<object>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken ct) =>
        ToActionResult(await revokeHandler.HandleAsync(new RevokeRefreshTokenCommand(request.RefreshToken), ct));

    [AllowAnonymous]
    [HttpPost(ApiRoutes.Auth.External)]
    [ProducesResponseType<ApiResponse<AuthTokens>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExternalLogin(string provider, ExternalLoginRequest request, CancellationToken ct) =>
        ToActionResult(await externalHandler.HandleAsync(new ExternalLoginCommand(provider, request.Credential), ct));

    [Authorize]
    [HttpGet(ApiRoutes.Auth.Me)]
    [ProducesResponseType<ApiResponse<CurrentUserResponse>>(StatusCodes.Status200OK)]
    public IActionResult Me() => Success(new CurrentUserResponse(
        User.FindFirst(AppClaimTypes.Subject)?.Value,
        User.FindFirst(AppClaimTypes.Email)?.Value,
        User.FindAll(AppClaimTypes.Role).Select(c => c.Value).ToList(),
        User.FindAll(AppClaimTypes.Permission).Select(c => c.Value).ToList()));
}
