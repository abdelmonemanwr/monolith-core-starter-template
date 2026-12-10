using System.Diagnostics;
using Microsoft.Extensions.Options;
using Monolith.Api.Constants;
using Monolith.Api.Logging;
using Monolith.Api.Options;

namespace Monolith.Api.Middleware;

/// <summary>
/// Opens the enrichment scope (CorrelationId, TraceId, UserId, TenantId) for everything downstream and writes one
/// summary line per request. Sits outside exception handling so it records the final status (e.g. the 500 the
/// handler produced). Works with any <c>ILogger</c> provider; Serilog/OpenTelemetry plug in at the composition root.
/// </summary>
public sealed class RequestLoggingMiddleware(
    RequestDelegate next,
    ILogger<RequestLoggingMiddleware> logger,
    IOptions<RequestLoggingSettings> options)
{
    private readonly int _slowThresholdMs = options.Value.SlowRequestThresholdMs;
    private readonly HashSet<string> _sensitiveKeys = SensitiveDataRedactor.BuildKeySet(options.Value.SensitiveQueryKeys);

    public async Task InvokeAsync(HttpContext context)
    {
        using var scope = logger.BeginScope(new RequestLogScope(context));
        var start = Stopwatch.GetTimestamp();

        try
        {
            await next(context);
        }
        finally
        {
            LogSummary(context, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }

    private void LogSummary(HttpContext context, double elapsedMs)
    {
        var status = context.Response.StatusCode;
        var path = context.Request.Path;

        // Probes fire every few seconds; keep them out of Information so they do not drown real traffic.
        var level = path.StartsWithSegments("/" + ApiRoutes.Health.Base) ? LogLevel.Debug
            : status >= StatusCodes.Status500InternalServerError ? LogLevel.Error
            : elapsedMs > _slowThresholdMs ? LogLevel.Warning
            : LogLevel.Information;

        if (!logger.IsEnabled(level)) return;

        logger.Log(level, "HTTP {Method} {Path}{Query} responded {StatusCode} in {ElapsedMs:0.0} ms",
            context.Request.Method, path.Value, SensitiveDataRedactor.RedactQuery(context.Request.QueryString, _sensitiveKeys),
            status, elapsedMs);
    }
}
