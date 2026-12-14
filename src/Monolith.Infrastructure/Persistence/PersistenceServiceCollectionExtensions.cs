using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Settings;
using Monolith.Infrastructure.Idempotency;

namespace Monolith.Infrastructure.Persistence;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// Chooses the persistence provider from <c>Persistence:Provider</c>. InMemory keeps the Part 3 placeholders
    /// (nothing registered here except the in-memory idempotency store). SqlServer registers EF-backed stores BEFORE
    /// <c>AddSecurity</c> runs, so its <c>TryAdd</c> placeholders yield, exactly as Part 3 documented.
    /// </summary>
    internal static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<PersistenceSettings>()
            .Bind(configuration.GetSection(SettingsSections.Persistence))
            .Validate(PersistenceSettings.IsValid, "Persistence needs a known Provider and CommandTimeoutSeconds between 1 and 600.")
            .ValidateOnStart();

        services.AddOptions<IdempotencySettings>()
            .Bind(configuration.GetSection(SettingsSections.Idempotency))
            .Validate(IdempotencySettings.IsValid, "Idempotency needs RetentionHours 1-168 and LockTimeoutSeconds 5-600.")
            .ValidateOnStart();

        var settings = configuration.GetSection(SettingsSections.Persistence).Get<PersistenceSettings>() ?? new PersistenceSettings();

        if (settings.Provider == PersistenceProvider.InMemory)
        {
            services.TryAddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
            return services;
        }

        // Fail at startup with an actionable message instead of on the first query.
        var connectionString = configuration.GetConnectionString(ConnectionStringNames.Default);
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                $"Persistence:Provider is SqlServer but ConnectionStrings:{ConnectionStringNames.Default} is not set. " +
                "Provide it via user-secrets or an environment variable (never source control), or set Persistence:Provider to InMemory.");

        services.AddSingleton<AuditableEntityInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseSqlServer(connectionString, sql =>
            {
                sql.CommandTimeout(settings.CommandTimeoutSeconds);
                sql.EnableRetryOnFailure(); // transient faults (failover, throttling) are retried by the provider
            })
            .AddInterceptors(provider.GetRequiredService<AuditableEntityInterceptor>()));

        // Plain Add (not TryAdd): these must win over the placeholders registered afterwards.
        services.AddScoped<IRefreshTokenStore, EfRefreshTokenStore>();
        services.AddScoped<IUserDirectory, EfUserDirectory>();
        services.AddScoped<IIdempotencyStore, EfIdempotencyStore>();

        services.AddHostedService<DatabaseInitializer>();

        return services;
    }

    /// <summary>
    /// Readiness check ("can we reach the database?"). Healthy without a database when the in-memory provider is used.
    /// Register with the Api's readiness tag; liveness deliberately has no dependencies.
    /// </summary>
    public static IHealthChecksBuilder AddPersistenceHealthCheck(this IHealthChecksBuilder builder, params string[] tags) =>
        builder.AddCheck<DatabaseHealthCheck>("database", tags: tags);
}
