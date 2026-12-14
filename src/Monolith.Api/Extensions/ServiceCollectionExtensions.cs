using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Monolith.Api.Constants;
using Monolith.Api.Context;
using Monolith.Api.Contracts.Responses;
using Monolith.Api.Errors;
using Monolith.Api.Options;
using Monolith.Api.Serialization;
using Monolith.Application.Abstractions.Context;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Infrastructure.Persistence;

namespace Monolith.Api.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Presentation-layer registrations: envelope, JSON policy, localization, request context, health, options.</summary>
    public static IServiceCollection AddApi(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IRequestContext, HttpRequestContext>();
        services.AddScoped<IIdempotencyContext, HttpIdempotencyContext>();

        // Stateless and built only from singletons (clock, localizer), so one shared instance serves middleware and controllers.
        services.AddSingleton<ApiResponseFactory>();

        // Fail fast at startup on a bad config instead of on the first request.
        services.AddOptions<LocalizationSettings>()
            .BindConfiguration(ConfigurationSections.Localization)
            .Validate(LocalizationSettings.IsValid, "Localization:SupportedCultures must be non-empty and contain Localization:DefaultCulture.")
            .ValidateOnStart();

        services.AddOptions<RequestLoggingSettings>()
            .BindConfiguration(ConfigurationSections.RequestLogging)
            .Validate(s => s.SlowRequestThresholdMs > 0, "RequestLogging:SlowRequestThresholdMs must be positive.")
            .ValidateOnStart();

        services.AddOptions<RequestLocalizationOptions>()
            .Configure<IOptions<LocalizationSettings>>(ConfigureRequestLocalization);

        services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));

        services
            .AddControllers()
            .AddJsonOptions(options => ApiJson.Configure(options.JsonSerializerOptions))
            .ConfigureApiBehaviorOptions(options =>
            {
                // Status-code pages middleware renders the envelope for bodiless 4xx; MVC's ProblemDetails mapping would pre-empt it.
                options.SuppressMapClientErrors = true;

                // [ApiController] automatic 400s now use the standard envelope with per-field errors.
                options.InvalidModelStateResponseFactory = actionContext =>
                {
                    var http = actionContext.HttpContext;
                    var responses = http.RequestServices.GetRequiredService<ApiResponseFactory>();
                    var error = ModelStateErrors.ToError(actionContext.ModelState);

                    return new ObjectResult(responses.Failure(error, http.GetTraceId()))
                    {
                        StatusCode = StatusCodes.Status400BadRequest
                    };
                };
            });

        // Liveness = "process is up" (no dependencies, or a restart loop would follow a DB blip).
        // Readiness = dependencies; later parts add their checks with HealthTags.Ready.
        services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), tags: [HealthTags.Live])
            .AddPersistenceHealthCheck(HealthTags.Ready);

        services.AddOpenApi();

        return services;
    }

    private static void ConfigureRequestLocalization(RequestLocalizationOptions options, IOptions<LocalizationSettings> settings)
    {
        var config = settings.Value;
        var cultures = config.SupportedCultures.Select(c => new CultureInfo(c)).ToList();

        options.DefaultRequestCulture = new RequestCulture(config.DefaultCulture);
        options.SupportedCultures = cultures;
        options.SupportedUICultures = cultures;
        options.ApplyCurrentCultureToResponseHeaders = true;

        // API-only: no query-string/cookie providers. Explicit header first, then standard Accept-Language;
        // an unsupported value simply falls through to the next provider and finally the default culture.
        options.RequestCultureProviders = new List<IRequestCultureProvider>
        {
            new CustomRequestCultureProvider(ReadLanguageHeader),
            new AcceptLanguageHeaderRequestCultureProvider()
        };
    }

    private static Task<ProviderCultureResult?> ReadLanguageHeader(HttpContext context)
    {
        var value = context.Request.Headers[CustomHeaderNames.Language].FirstOrDefault();
        return Task.FromResult<ProviderCultureResult?>(
            string.IsNullOrWhiteSpace(value) ? null : new ProviderCultureResult(value));
    }
}
