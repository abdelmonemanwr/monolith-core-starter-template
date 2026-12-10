using System.Diagnostics;
using System.Security.Claims;
using Monolith.Api.Constants;

namespace Monolith.Api.Extensions;

public static class HttpContextExtensions
{
    /// <summary>W3C trace id when available (matches distributed traces), otherwise ASP.NET's request identifier.</summary>
    public static string GetTraceId(this HttpContext context) =>
        Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier;

    /// <summary>The caller's valid <c>X-Correlation-Id</c>, or the trace id when none/invalid was sent.</summary>
    public static string GetCorrelationId(this HttpContext context) =>
        context.Items.TryGetValue(HttpContextItemKeys.CorrelationId, out var value) && value is string id
            ? id
            : context.GetTraceId();

    public static string? GetUserId(this HttpContext context) =>
        context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? context.User.FindFirst(ClaimNames.Subject)?.Value;

    public static string? GetTenantId(this HttpContext context) =>
        context.User.FindFirst(ClaimNames.TenantId)?.Value;
}
