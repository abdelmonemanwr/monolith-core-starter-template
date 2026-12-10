using System.Diagnostics;
using Monolith.Api.Extensions;
using Monolith.Application.Abstractions.Context;

namespace Monolith.Api.Context;

/// <summary>HTTP-backed <see cref="IRequestContext"/>. Reads lazily, so user/tenant are right even if resolved before authentication runs.</summary>
internal sealed class HttpRequestContext(IHttpContextAccessor accessor) : IRequestContext
{
    public string CorrelationId =>
        accessor.HttpContext?.GetCorrelationId() ?? Activity.Current?.TraceId.ToString() ?? string.Empty;

    public string? UserId => accessor.HttpContext?.GetUserId();

    public string? TenantId => accessor.HttpContext?.GetTenantId();
}
