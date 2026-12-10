using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monolith.Application.Abstractions.Localization;
using Monolith.Application.Abstractions.Time;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Time;

namespace Monolith.Infrastructure;

public static class DependencyInjection
{
    /// <param name="services">Service collection of the composition root.</param>
    /// <param name="configuration">
    /// Not read yet; present so later parts (persistence, auth, storage, payments) bind their options here
    /// without changing the call site in <c>Program.cs</c>.
    /// </param>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // TryAdd: lets integration tests register a fake TimeProvider before this runs and win.
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IDateTimeProvider, SystemDateTimeProvider>();

        // Both are stateless/thread-safe and culture is read per call, so singletons are safe.
        services.TryAddSingleton<ITimeZoneService, TimeZoneService>();
        services.TryAddSingleton<IMessageLocalizer, ResourceMessageLocalizer>();

        return services;
    }
}
