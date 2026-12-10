using System.Collections;
using Monolith.Api.Extensions;
using Monolith.Application.Common.Constants;

namespace Monolith.Api.Middleware;

/// <summary>
/// Logging scope whose values are read when a log line is written, not when the scope opens. The scope is opened
/// before authentication, so UserId/TenantId would otherwise always be empty.
/// </summary>
internal sealed class RequestLogScope(HttpContext context) : IReadOnlyList<KeyValuePair<string, object?>>
{
    public int Count => 4;

    public KeyValuePair<string, object?> this[int index] => index switch
    {
        0 => new(LogProperties.CorrelationId, context.GetCorrelationId()),
        1 => new(LogProperties.TraceId, context.GetTraceId()),
        2 => new(LogProperties.UserId, context.GetUserId()),
        3 => new(LogProperties.TenantId, context.GetTenantId()),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
            yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString() =>
        $"{LogProperties.CorrelationId}={context.GetCorrelationId()}";
}
