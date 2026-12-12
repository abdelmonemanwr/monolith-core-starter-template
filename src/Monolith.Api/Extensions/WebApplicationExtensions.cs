using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Monolith.Api.Constants;
using Monolith.Api.Middleware;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Common.Settings;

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
    /// <item>StatusCodePages: envelope for bodiless 4xx (routing misses, 401/403 challenges).</item>
    /// <item>HttpsRedirection.</item>
    /// <item>MediaStaticFiles: serves uploads before authentication runs (cheap, and public by design); a miss falls through to a 404 envelope.</item>
    /// <item>Authentication, then Authorization: after routing (added implicitly at the start), before endpoints.</item>
    /// <item>Endpoints: controllers, health probes, OpenAPI (dev only); the latter two are explicitly anonymous.</item>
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

        app.UseMediaStaticFiles();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();

        // Probes and OpenAPI must stay reachable without a token now that the fallback policy protects everything else.
        app.MapHealthChecks(ApiRoutes.Health.Live, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(HealthTags.Live)
        }).AllowAnonymous();
        app.MapHealthChecks(ApiRoutes.Health.Ready, new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(HealthTags.Ready)
        }).AllowAnonymous();

        if (app.Environment.IsDevelopment())
            app.MapOpenApi().AllowAnonymous();

        return app;
    }

    /// <summary>
    /// Serves uploaded media from the local storage root under <c>Storage:Local:RequestPath</c>, and nothing else
    /// (no default wwwroot, no directory browsing). Rules: only the known file types are served (everything else is a
    /// 404, never a guessed MIME type), responses are <c>nosniff</c> with a locked-down CSP, and the root is the
    /// only directory exposed (the provider also hides dot-files).
    /// </summary>
    public static WebApplication UseMediaStaticFiles(this WebApplication app)
    {
        var local = app.Services.GetRequiredService<IOptions<StorageSettings>>().Value.Local;
        var root = local.ResolveRootPath(app.Environment.ContentRootPath);
        Directory.CreateDirectory(root); // PhysicalFileProvider throws if the directory is missing

        // Replace (not extend) the default extension map so only our verified types resolve to a content type.
        var contentTypes = new FileExtensionContentTypeProvider(
            KnownFileTypes.ContentTypesByExtension.ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase));

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(root),
            RequestPath = local.RequestPath,
            ContentTypeProvider = contentTypes,
            ServeUnknownFileTypes = false,
            OnPrepareResponse = context =>
            {
                var headers = context.Context.Response.Headers;
                headers[HeaderNames.XContentTypeOptions] = StaticFileDefaults.NoSniff;
                headers[HeaderNames.ContentSecurityPolicy] = StaticFileDefaults.LockedDownCsp;
                headers[HeaderNames.CacheControl] = $"public,max-age={local.CacheSeconds}";
            }
        });

        return app;
    }
}
