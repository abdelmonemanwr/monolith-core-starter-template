using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Jobs;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;

namespace Monolith.Infrastructure.Jobs;

internal sealed record QueuedJob(string Id, string Name, Func<IServiceProvider, CancellationToken, Task> Run);

/// <summary>Declares a recurring job at startup; the interval is read from settings when the worker starts.</summary>
internal sealed record RecurringJobRegistration(string JobId, Type JobType, Func<BackgroundJobSettings, TimeSpan> Interval);

/// <summary>
/// In-process <see cref="IBackgroundJobService"/>: a bounded channel drained by <see cref="BackgroundJobWorker"/>.
/// Dependency-free and fine for a template, with known limits: queued work is lost on restart, there are no retries
/// and nothing is shared across instances. A durable engine (Hangfire, Quartz) replaces it by implementing the same interface.
/// </summary>
internal sealed class InProcessBackgroundJobService : IBackgroundJobService
{
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(1);

    private sealed class RecurringEntry(Type jobType, TimeSpan interval, DateTime nextRunUtc)
    {
        public Type JobType { get; set; } = jobType;
        public TimeSpan Interval { get; set; } = interval;
        public DateTime NextRunUtc { get; set; } = nextRunUtc;

        /// <summary>True from enqueue until the run finishes: stops a slow job from overlapping itself.</summary>
        public bool Active { get; set; }
    }

    private readonly Channel<QueuedJob> _queue;
    private readonly Dictionary<string, RecurringEntry> _recurring = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly IDateTimeProvider _clock;
    private readonly bool _enabled;

    public InProcessBackgroundJobService(IOptions<BackgroundJobSettings> options, IDateTimeProvider clock)
    {
        _clock = clock;
        _enabled = options.Value.Enabled;
        _queue = Channel.CreateBounded<QueuedJob>(new BoundedChannelOptions(options.Value.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait // TryWrite then fails fast, which Enqueue turns into an exception
        });
    }

    internal ChannelReader<QueuedJob> Reader => _queue.Reader;

    public string Enqueue<TJob>() where TJob : class, IBackgroundJob =>
        EnqueueCore(typeof(TJob).Name, (sp, ct) => ActivatorUtilities.GetServiceOrCreateInstance<TJob>(sp).ExecuteAsync(ct));

    public string Enqueue<TJob, TArgs>(TArgs args) where TJob : class, IBackgroundJob<TArgs> =>
        EnqueueCore(typeof(TJob).Name, (sp, ct) => ActivatorUtilities.GetServiceOrCreateInstance<TJob>(sp).ExecuteAsync(args, ct));

    public void AddOrUpdateRecurring<TJob>(string jobId, TimeSpan interval) where TJob : class, IBackgroundJob =>
        AddOrUpdateRecurring(jobId, typeof(TJob), interval);

    internal void AddOrUpdateRecurring(string jobId, Type jobType, TimeSpan interval)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        ArgumentOutOfRangeException.ThrowIfLessThan(interval, MinInterval);

        lock (_gate)
        {
            // First run is one interval from now (not immediately), so a fleet restart does not stampede.
            var next = _clock.UtcNow.Add(interval);

            if (_recurring.TryGetValue(jobId, out var existing))
            {
                existing.JobType = jobType;
                existing.Interval = interval;
                existing.NextRunUtc = next;
            }
            else
            {
                _recurring[jobId] = new RecurringEntry(jobType, interval, next);
            }
        }
    }

    public bool RemoveRecurring(string jobId)
    {
        lock (_gate)
        {
            return _recurring.Remove(jobId);
        }
    }

    /// <summary>Queues every recurring job that is due and not already queued/running. Called by the worker's timer; public to tests via InternalsVisibleTo.</summary>
    /// <returns>Number of jobs queued.</returns>
    internal int EnqueueDueRecurring(DateTime nowUtc)
    {
        var queued = 0;

        lock (_gate)
        {
            foreach (var (jobId, entry) in _recurring)
            {
                if (entry.Active || nowUtc < entry.NextRunUtc) continue;

                entry.Active = true;
                entry.NextRunUtc = nowUtc.Add(entry.Interval);

                var captured = entry;
                var jobType = entry.JobType;
                var job = new QueuedJob(NewId(), jobType.Name, async (sp, ct) =>
                {
                    try
                    {
                        await ((IBackgroundJob)ActivatorUtilities.GetServiceOrCreateInstance(sp, jobType)).ExecuteAsync(ct);
                    }
                    finally
                    {
                        lock (_gate) captured.Active = false;
                    }
                });

                if (_queue.Writer.TryWrite(job))
                    queued++;
                else
                    entry.Active = false; // queue full: skip this tick, try again next poll
            }
        }

        return queued;
    }

    private string EnqueueCore(string name, Func<IServiceProvider, CancellationToken, Task> run)
    {
        if (!_enabled)
            throw new InvalidOperationException("Background jobs are disabled (BackgroundJobs:Enabled = false).");

        var job = new QueuedJob(NewId(), name, run);
        return _queue.Writer.TryWrite(job)
            ? job.Id
            : throw new InvalidOperationException("The background job queue is full.");
    }

    private static string NewId() => Guid.CreateVersion7().ToString("N");
}
