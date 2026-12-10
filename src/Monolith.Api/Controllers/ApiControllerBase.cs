using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Monolith.Api.Contracts.Responses;
using Monolith.Application.Abstractions.Time;
using Monolith.Domain.Results;

namespace Monolith.Api.Controllers;

/// <summary>
/// Base for all controllers: wraps results in <see cref="ApiResponse{T}"/> and maps <see cref="ErrorType"/> to HTTP
/// status in exactly one place.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    // Resolved lazily from RequestServices so derived controllers keep their own constructors free of
    // clock plumbing. Trade-off: a mild service-locator, accepted for a base class that every controller shares.
    private IDateTimeProvider Clock => HttpContext.RequestServices.GetRequiredService<IDateTimeProvider>();

    // Prefer the W3C trace id so it matches distributed traces; fall back to ASP.NET's identifier.
    protected string TraceId => Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier;

    protected IActionResult Success<T>(T data, string? message = null) =>
        Ok(ApiResponse.Ok(data, TraceId, Clock.UtcNow, message));

    protected IActionResult ToActionResult(Result result) =>
        result.IsSuccess
            ? Ok(ApiResponse.OkEmpty(TraceId, Clock.UtcNow))
            : Failure(result.Error);

    protected IActionResult ToActionResult<T>(Result<T> result) =>
        result.IsSuccess ? Success(result.Value) : Failure(result.Error);

    protected IActionResult Failure(Error error)
    {
        var body = ApiResponse.Fail([new ApiError(error.Code, error.Description)], TraceId, Clock.UtcNow);
        return StatusCode(MapStatusCode(error.Type), body);
    }

    private static int MapStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };
}
