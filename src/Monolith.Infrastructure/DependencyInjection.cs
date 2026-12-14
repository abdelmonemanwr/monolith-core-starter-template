using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monolith.Application.Abstractions.Localization;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Storage;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Settings;
using Monolith.Infrastructure.Jobs;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Persistence;
using Monolith.Infrastructure.Security;
using Monolith.Infrastructure.Storage;
using Monolith.Infrastructure.Time;

namespace Monolith.Infrastructure;

public static class DependencyInjection
{
    /// <param name="services">Service collection of the composition root.</param>
    /// <param name="configuration">Source for the Auth and Storage options (the Api reads the same options from DI).</param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // TryAdd: lets integration tests register a fake TimeProvider before this runs and win.
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

        // Both are stateless/thread-safe and culture is read per call, so singletons are safe.
        services.TryAddSingleton<ITimeZoneService, TimeZoneService>();
        services.TryAddSingleton<IMessageLocalizer, ResourceMessageLocalizer>();

        AddSettings(services, configuration);

        // Before AddSecurity: the SQL provider registers EF stores that the TryAdd placeholders below must not replace.
        services.AddPersistence(configuration);
        AddSecurity(services);

        services.TryAddSingleton<IFileStorageService, LocalFileStorageService>();

        services.AddBackgroundJobs(configuration);

        return services;
    }

    // ValidateOnStart: a missing signing key or a bad upload rule stops the host at startup, not on the first request.
    private static void AddSettings(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(SettingsSections.Jwt))
            .Validate(JwtSettings.IsValid,
                "Auth:Jwt needs Issuer, Audience, a SigningKey of at least 32 bytes (set it via user-secrets or environment), AccessTokenMinutes 1-60 and ClockSkewSeconds 0-300.")
            .ValidateOnStart();

        services.AddOptions<RefreshTokenSettings>()
            .Bind(configuration.GetSection(SettingsSections.RefreshToken))
            .Validate(RefreshTokenSettings.IsValid, "Auth:RefreshToken:LifetimeDays must be between 1 and 90.")
            .ValidateOnStart();

        services.AddOptions<DevUsersSettings>()
            .Bind(configuration.GetSection(SettingsSections.DevUsers));

        services.AddOptions<StorageSettings>()
            .Bind(configuration.GetSection(SettingsSections.Storage))
            .Validate(StorageSettings.IsValid,
                "Storage needs a valid Local section and, for every media category, a MaxSizeBytes up to the request ceiling and AllowedExtensions drawn from the known file types.")
            .ValidateOnStart();
    }

    private static void AddSecurity(IServiceCollection services)
    {
        services.TryAddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.TryAddSingleton<ISecureTokenGenerator, SecureTokenGenerator>();
        services.TryAddSingleton<IAccessTokenService, JwtAccessTokenService>();

        // Placeholders until the persistence part; replace by registering real implementations first (TryAdd yields).
        services.TryAddSingleton<IRefreshTokenStore, InMemoryRefreshTokenStore>();
        services.TryAddSingleton<IUserDirectory, InMemoryUserDirectory>();
    }
}
