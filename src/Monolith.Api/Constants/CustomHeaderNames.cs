namespace Monolith.Api.Constants;

/// <summary>Project-specific HTTP headers (standard ones live in <c>Microsoft.Net.Http.Headers.HeaderNames</c>).</summary>
public static class CustomHeaderNames
{
    public const string CorrelationId = "X-Correlation-Id";
    public const string IdempotencyKey = "Idempotency-Key";

    /// <summary>Set to <see cref="ReplayedValue"/> on responses served from a stored outcome instead of a fresh execution.</summary>
    public const string IdempotencyReplayed = "Idempotency-Replayed";
    public const string ReplayedValue = "true";

    /// <summary>Explicit language override; wins over <c>Accept-Language</c> (handy for apps that cannot control the browser header).</summary>
    public const string Language = "X-Language";
}
