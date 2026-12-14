using Monolith.Api.Constants;
using Monolith.Application.Abstractions.Idempotency;

namespace Monolith.Api.Context;

/// <summary>Reads <c>Idempotency-Key</c> and announces replays with <c>Idempotency-Replayed: true</c>.</summary>
internal sealed class HttpIdempotencyContext(IHttpContextAccessor accessor) : IIdempotencyContext
{
    public string? Key
    {
        get
        {
            // ToString() joins repeated headers with commas, which the key allow-list rejects: ambiguity fails closed.
            var value = accessor.HttpContext?.Request.Headers[CustomHeaderNames.IdempotencyKey].ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    public void MarkReplayed()
    {
        if (accessor.HttpContext is { } http)
            http.Response.Headers[CustomHeaderNames.IdempotencyReplayed] = CustomHeaderNames.ReplayedValue;
    }
}
