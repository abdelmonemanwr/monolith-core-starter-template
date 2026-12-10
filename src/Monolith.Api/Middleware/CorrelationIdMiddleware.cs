using Monolith.Api.Constants;
using Monolith.Api.Extensions;

namespace Monolith.Api.Middleware;

/// <summary>
/// Establishes the correlation id for the request: honours a well-formed inbound <c>X-Correlation-Id</c> (so a call
/// chain keeps one id across services), otherwise falls back to the W3C trace id. Echoed on the response.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    private const int MaxLength = 64;

    public Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[CustomHeaderNames.CorrelationId].FirstOrDefault();
        var correlationId = IsWellFormed(incoming) ? incoming! : context.GetTraceId();

        context.Items[HttpContextItemKeys.CorrelationId] = correlationId;
        context.Response.Headers[CustomHeaderNames.CorrelationId] = correlationId;

        return next(context);
    }

    /// <summary>Allow-list, not sanitize: the value ends up in logs and a response header (log/header injection).</summary>
    public static bool IsWellFormed(string? value) =>
        !string.IsNullOrEmpty(value)
        && value.Length <= MaxLength
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');
}
