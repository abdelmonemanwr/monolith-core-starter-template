using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Monolith.Api.Constants;
using Monolith.Api.Middleware;

namespace Monolith.Api.Extensions;

public static class WebApplicationExtensions
{
    /// <summary>
    /// The request pipeline, in order (outermost first). Order matters; each line says why it sits where it does.
    /// <list type="number">
    /// <item>CorrelationId: first, so every later log line and response carries the id.</item>
    /// <item>RequestLogging: wraps the rest, so the summary shows the final status (including handled 500s).</item>
    /// <item>RequestLocalization: before exception handling so error messages are already in the caller's language.</item>
    /// <item>GlobalException: converts any exception below it into the envelope.</item>
    /// <item>StatusCodePages: envelope for bodiless 4xx (routing misses, auth challenges).</item>
    /// <item>HttpsRedirection.</item>
    /// <item>(Part 3) Authentication, Authorization: after routing, before endpoints.</item>
    /// <item>Endpoints: controllers, health probes, OpenAPI (dev only).</item>
    /// </list>
    /// </summary>
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<RequestLoggingMiddleware>();
        app.UseRequestLocalization();
        app.UseMiddleware<GlobalExceptionMiddleware>();
        app.UseStatusCodePages(ApiStatusCodePages.WriteAsync);
        app.UseHttpsRedirection();

        app.MapControllers();

        app.MapHealthChecks(ApiRoutes.Health.Live, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(HealthTags.Live)
        });
        app.MapHealthChecks(ApiRoutes.Health.Ready, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(HealthTags.Ready)
        });

        if (app.Environment.IsDevelopment())
            app.MapOpenApi();

        return app;
    }
}
