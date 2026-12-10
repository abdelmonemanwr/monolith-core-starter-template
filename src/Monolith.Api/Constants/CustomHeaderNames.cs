namespace Monolith.Api.Constants;

/// <summary>Project-specific HTTP headers (standard ones live in <c>Microsoft.Net.Http.Headers.HeaderNames</c>).</summary>
public static class CustomHeaderNames
{
    public const string CorrelationId = "X-Correlation-Id";
    public const string IdempotencyKey = "Idempotency-Key";
}
