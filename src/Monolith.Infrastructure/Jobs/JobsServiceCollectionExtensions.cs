using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monolith.Application.Abstractions.Jobs;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Jobs;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Auth.Jobs;

namespace Monolith.Infrastructure.Jobs;

internal static class JobsServiceCollectionExtensions
{
    internal static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<BackgroundJobSettings>()
            .Bind(configuration.GetSection(SettingsSections.BackgroundJobs))
            .Validate(BackgroundJobSettings.IsValid,
                "BackgroundJobs needs WorkerCount 1-16, QueueCapacity 1-100000, SchedulerPollSeconds 1-60, positive purge intervals and RefreshTokenRetentionDays 0-365.")
            .ValidateOnStart();

        // One instance serves both the public interface and the worker that drains its queue.
        services.TryAddSingleton<InProcessBackgroundJobService>();
        services.TryAddSingleton<IBackgroundJobService>(sp => sp.GetRequiredService<InProcessBackgroundJobService>());

        // The template's own housekeeping. Add more registrations the same way (or call AddOrUpdateRecurring at runtime).
        services.AddSingleton(new RecurringJobRegistration(
            BackgroundJobIds.PurgeRefreshTokens, typeof(PurgeExpiredRefreshTokensJob),
            s => TimeSpan.FromMinutes(s.RefreshTokenPurgeIntervalMinutes)));
        services.AddSingleton(new RecurringJobRegistration(
            BackgroundJobIds.PurgeIdempotencyRecords, typeof(PurgeExpiredIdempotencyRecordsJob),
            s => TimeSpan.FromMinutes(s.IdempotencyPurgeIntervalMinutes)));

        services.AddHostedService<BackgroundJobWorker>();

        return services;
    }
}
