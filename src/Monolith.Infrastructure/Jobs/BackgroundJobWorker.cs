using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Behaviors;
using Monolith.Application.Common.Constants;
using Monolith.Application.Common.Settings;

namespace Monolith.Infrastructure.Jobs;

/// <summary>
/// Hosted service that drains the job queue with N workers and feeds due recurring jobs into it. Each job runs in its
/// own DI scope (so it can use scoped stores) and inside a trace span + log scope. A failing job is logged and
/// swallowed: one bad job must never stop the worker.
/// </summary>
internal sealed class BackgroundJobWorker(
    InProcessBackgroundJobService jobs,
    IEnumerable<RecurringJobRegistration> registrations,
    IServiceScopeFactory scopes,
    IDateTimeProvider clock,
    TimeProvider timeProvider,
    IOptions<BackgroundJobSettings> options,
    ILogger<BackgroundJobWorker> logger) : BackgroundService
{
    private readonly BackgroundJobSettings _settings = options.Value;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        if (_settings.Enabled)
        {
            foreach (var registration in registrations)
                jobs.AddOrUpdateRecurring(registration.JobId, registration.JobType, registration.Interval(_settings));
        }

        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            logger.LogInformation("Background jobs are disabled");
            return;
        }

        var loops = Enumerable.Range(0, _settings.WorkerCount)
            .Select(_ => ConsumeAsync(stoppingToken))
            .Append(ScheduleAsync(stoppingToken))
            .ToList();

        try
        {
            await Task.WhenAll(loops);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task ScheduleAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_settings.SchedulerPollSeconds), timeProvider);
        while (await timer.WaitForNextTickAsync(cancellationToken))
            jobs.EnqueueDueRecurring(clock.UtcNow);
    }

    private async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        await foreach (var job in jobs.Reader.ReadAllAsync(cancellationToken))
            await RunAsync(job, cancellationToken);
    }

    private async Task RunAsync(QueuedJob job, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var activity = ApplicationTelemetry.Source.StartActivity($"job {job.Name}");
        using var logScope = logger.BeginScope(new Dictionary<string, object?>
        {
            [LogProperties.JobId] = job.Id,
            [LogProperties.JobName] = job.Name
        });

        var start = Stopwatch.GetTimestamp();
        try
        {
            await job.Run(scope.ServiceProvider, cancellationToken);
            logger.LogDebug("Background job {JobName} completed in {ElapsedMs:0.0} ms",
                job.Name, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("Background job {JobName} cancelled by shutdown", job.Name);
        }
        catch (Exception exception)
        {
            activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
            logger.LogError(exception, "Background job {JobName} failed after {ElapsedMs:0.0} ms",
                job.Name, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
    }
}
