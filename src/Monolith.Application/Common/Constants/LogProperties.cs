namespace Monolith.Application.Common.Constants;

/// <summary>Structured-logging property names, shared so every log line uses the same keys.</summary>
public static class LogProperties
{
    public const string CorrelationId = "CorrelationId";
    public const string TraceId = "TraceId";
    public const string UserId = "UserId";
    public const string TenantId = "TenantId";
    public const string JobId = "JobId";
    public const string JobName = "JobName";
}
