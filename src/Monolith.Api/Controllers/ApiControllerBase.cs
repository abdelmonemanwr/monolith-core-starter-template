using Microsoft.AspNetCore.Mvc;
using Monolith.Api.Contracts.Responses;
using Monolith.Api.Extensions;
using Monolith.Domain.Results;

namespace Monolith.Api.Controllers;

/// <summary>
/// Base for all controllers: wraps results in <see cref="ApiResponse{T}"/> and maps <see cref="ErrorType"/> to HTTP
/// status in exactly one place (<see cref="ApiResponseFactory"/>), shared with the exception middleware.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    // Resolved lazily from RequestServices so derived controllers keep their own constructors free of
    // plumbing. Trade-off: a mild service-locator, accepted for a base class that every controller shares.
    private ApiResponseFactory Responses => HttpContext.RequestServices.GetRequiredService<ApiResponseFactory>();

    protected string TraceId => HttpContext.GetTraceId();

    protected IActionResult Success<T>(T data, string? message = null) =>
        Ok(Responses.Success(data, TraceId, message));

    protected IActionResult ToActionResult(Result result) =>
        result.IsSuccess
            ? Ok(Responses.SuccessEmpty(TraceId))
            : Failure(result.Error);

    protected IActionResult ToActionResult<T>(Result<T> result) =>
        result.IsSuccess ? Success(result.Value) : Failure(result.Error);

    protected IActionResult Failure(Error error) =>
        StatusCode(ApiResponseFactory.StatusCodeFor(error.Type), Responses.Failure(error, TraceId));
}
