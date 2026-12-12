using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Monolith.Api.Constants;
using Monolith.Api.Contracts.Responses;
using Monolith.Application.Abstractions.Time;

namespace Monolith.Api.Controllers;

/// <summary>Sample endpoint demonstrating the envelope; safe to delete once real features exist.</summary>
[AllowAnonymous] // endpoints are authenticated by default (fallback policy); this sample opts out explicitly
[Route(ApiRoutes.SystemInfo.Controller)]
public sealed class SystemController(IDateTimeProvider clock) : ApiControllerBase
{
    [HttpGet(ApiRoutes.SystemInfo.Ping)]
    [ProducesResponseType<ApiResponse<PingResponse>>(StatusCodes.Status200OK)]
    public IActionResult Ping() => Success(new PingResponse(ServiceStatus.Healthy, clock.UtcNow));
}
