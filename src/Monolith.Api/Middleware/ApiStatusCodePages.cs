using Microsoft.AspNetCore.Diagnostics;
using Monolith.Api.Contracts.Responses;
using Monolith.Api.Errors;
using Monolith.Api.Extensions;

namespace Monolith.Api.Middleware;

/// <summary>Gives bodiless 401/403/404/405/415... (routing misses, auth challenges) the same envelope as everything else.</summary>
public static class ApiStatusCodePages
{
    public static Task WriteAsync(StatusCodeContext statusContext)
    {
        var context = statusContext.HttpContext;
        var responses = context.RequestServices.GetRequiredService<ApiResponseFactory>();
        var error = HttpErrors.FromStatusCode(context.Response.StatusCode);

        return context.Response.WriteAsJsonAsync(responses.Failure(error, context.GetTraceId()), context.RequestAborted);
    }
}
