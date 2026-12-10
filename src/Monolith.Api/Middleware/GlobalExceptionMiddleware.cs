using Monolith.Api.Constants;
using Monolith.Api.Contracts.Responses;
using Monolith.Api.Errors;
using Monolith.Api.Extensions;

namespace Monolith.Api.Middleware;

/// <summary>
/// Last line of defence: turns any exception into the standard envelope with the trace id, a localized message and
/// the right status. A custom middleware (rather than UseExceptionHandler) gives control over log levels: expected
/// domain failures are warnings without stack traces, only genuine bugs are errors.
/// </summary>
public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    ApiResponseFactory responses,
    ILogger<GlobalExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client hung up; nobody is listening, so no body and no error noise.
            logger.LogDebug("Request cancelled by the client: {Method} {Path}", context.Request.Method, context.Request.Path.Value);
            if (!context.Response.HasStarted)
                context.Response.StatusCode = HttpStatus.ClientClosedRequest;
        }
        catch (Exception exception)
        {
            if (context.Response.HasStarted)
            {
                // Headers are gone; a second body would corrupt the response. Surface it to the server instead.
                logger.LogError(exception, "Unhandled exception after the response started");
                throw;
            }

            var mapping = ExceptionMapper.Map(exception);

            if (mapping.StatusCode >= StatusCodes.Status500InternalServerError)
                logger.LogError(exception, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path.Value);
            else
                logger.LogWarning("Request failed with {ErrorCode} ({StatusCode}): {Reason}",
                    mapping.Error.Code, mapping.StatusCode, exception.Message);

            context.Response.StatusCode = mapping.StatusCode;
            context.Response.ContentLength = null; // inner components may have set a length for a body that never got written
            await context.Response.WriteAsJsonAsync(responses.Failure(mapping.Error, context.GetTraceId()), context.RequestAborted);
        }
    }
}
