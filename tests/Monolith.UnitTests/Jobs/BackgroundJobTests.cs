using System.Globalization;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Jobs;
using Monolith.Application.Common.Jobs;
using Monolith.Application.Common.Settings;
using Monolith.Application.Features.Auth.Jobs;
using Monolith.Domain.Constants;
using Monolith.Domain.Security;
using Monolith.Infrastructure.Idempotency;
using Monolith.Infrastructure.Jobs;
using Monolith.Infrastructure.Localization;
using Monolith.Infrastructure.Security;
using Monolith.UnitTests.Security;
using Monolith.UnitTests.Support;

namespace Monolith.UnitTests.Jobs;

public sealed class JobProbe
{
    public SemaphoreSlim Done { get; } = new(0);
    public List<string> Seen { get; } = [];
}

public sealed class RecordingJob(JobProbe probe) : IBackgroundJob
{
    public Task ExecuteAsync(CancellationToken cancellationToken)
    {
        lock (probe.Seen) probe.Seen.Add("recording");
        probe.Done.Release();
        return Task.CompletedTask;
    }
}

public sealed class ArgsJob(JobProbe probe) : IBackgroundJob<string>
{
    public Task ExecuteAsync(string args, CancellationToken cancellationToken)
    {
        lock (probe.Seen) probe.Seen.Add(args);
        probe.Done.Release();
        return Task.CompletedTask;
    }
}

public sealed class FailingJob : IBackgroundJob
{
    public Task ExecuteAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("job bug");
}

public class BackgroundJobServiceTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private sealed class Harness : IAsyncDisposable
    {
        public ServiceProvider Provider { get; }
        public MutableClock Clock { get; } = new(SecurityTestData.Utc(2026, 1, 1));
        public InProcessBackgroundJobService Jobs { get; }
        public BackgroundJobWorker Worker { get; }
        public JobProbe Probe => Provider.GetRequiredService<JobProbe>();

        public Harness(BackgroundJobSettings? settings = null)
        {
            settings ??= new BackgroundJobSettings { WorkerCount = 1 };
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddSingleton<JobProbe>();
            Provider = services.BuildServiceProvider();

            var options = Options.Create(settings);
            Jobs = new InProcessBackgroundJobService(options, Clock);
            Worker = new BackgroundJobWorker(
                Jobs, [], Provider.GetRequiredService<IServiceScopeFactory>(), Clock, TimeProvider.System, options,
                NullLogger<BackgroundJobWorker>.Instance);
        }

        public async ValueTask DisposeAsync()
        {
            await Worker.StopAsync(CancellationToken.None);
            await Provider.DisposeAsync();
        }
    }

    [Fact]
    public async Task Enqueued_job_runs_with_its_dependencies_in_a_scope()
    {
        await using var h = new Harness();
        await h.Worker.StartAsync(CancellationToken.None);

        h.Jobs.Enqueue<RecordingJob>();

        Assert.True(await h.Probe.Done.WaitAsync(Wait));
        Assert.Equal(new[] { "recording" }, h.Probe.Seen);
    }

    [Fact]
    public async Task Job_with_arguments_receives_them()
    {
        await using var h = new Harness();
        await h.Worker.StartAsync(CancellationToken.None);

        h.Jobs.Enqueue<ArgsJob, string>("payload-42");

        Assert.True(await h.Probe.Done.WaitAsync(Wait));
        Assert.Equal(new[] { "payload-42" }, h.Probe.Seen);
    }

    [Fact]
    public async Task A_failing_job_does_not_stop_the_worker()
    {
        await using var h = new Harness();
        await h.Worker.StartAsync(CancellationToken.None);

        h.Jobs.Enqueue<FailingJob>();
        h.Jobs.Enqueue<RecordingJob>();

        Assert.True(await h.Probe.Done.WaitAsync(Wait));
    }

    [Fact]
    public void Disabled_service_and_full_queue_refuse_new_work()
    {
        var disabled = new InProcessBackgroundJobService(Options.Create(new BackgroundJobSettings { Enabled = false }), new FixedClock(DateTime.UtcNow));
        Assert.Throws<InvalidOperationException>(() => disabled.Enqueue<RecordingJob>());

        var tiny = new InProcessBackgroundJobService(Options.Create(new BackgroundJobSettings { QueueCapacity = 1 }), new FixedClock(DateTime.UtcNow));
        tiny.Enqueue<RecordingJob>();
        Assert.Throws<InvalidOperationException>(() => tiny.Enqueue<RecordingJob>());
    }

    [Fact]
    public async Task Recurring_job_fires_when_due_and_never_overlaps_itself()
    {
        await using var h = new Harness();
        var t0 = h.Clock.UtcNow;
        h.Jobs.AddOrUpdateRecurring<RecordingJob>("rec", TimeSpan.FromMinutes(5));

        Assert.Equal(0, h.Jobs.EnqueueDueRecurring(t0.AddMinutes(4)));
        Assert.Equal(1, h.Jobs.EnqueueDueRecurring(t0.AddMinutes(5)));
        Assert.Equal(0, h.Jobs.EnqueueDueRecurring(t0.AddMinutes(11))); // previous run still queued/active

        Assert.True(h.Jobs.Reader.TryRead(out var queued));
        await queued.Run(h.Provider, CancellationToken.None);
        Assert.Equal(1, h.Jobs.EnqueueDueRecurring(t0.AddMinutes(11)));

        Assert.True(h.Jobs.RemoveRecurring("rec"));
        Assert.False(h.Jobs.RemoveRecurring("rec"));
    }

    [Fact]
    public void Recurring_interval_below_one_second_is_rejected()
    {
        var jobs = new InProcessBackgroundJobService(Options.Create(new BackgroundJobSettings()), new FixedClock(DateTime.UtcNow));
        Assert.Throws<ArgumentOutOfRangeException>(() => jobs.AddOrUpdateRecurring<RecordingJob>("x", TimeSpan.FromMilliseconds(10)));
    }
}

public class HousekeepingJobTests
{
    private static readonly DateTime T0 = SecurityTestData.Utc(2026, 1, 1);

    [Fact]
    public async Task Refresh_token_purge_deletes_tokens_expired_before_the_retention_cutoff_only()
    {
        var store = new InMemoryRefreshTokenStore();
        await store.AddAsync(RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "expired-long-ago", T0, T0.AddDays(1)), CancellationToken.None);
        await store.AddAsync(RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "expired-recently", T0, T0.AddDays(8)), CancellationToken.None);
        await store.AddAsync(RefreshToken.Issue(Guid.NewGuid(), "u", Guid.NewGuid(), "still-valid", T0, T0.AddDays(30)), CancellationToken.None);

        // Now = day 10, retention 7 days -> cutoff = day 3.
        var job = new PurgeExpiredRefreshTokensJob(
            store, new FixedClock(T0.AddDays(10)),
            Options.Create(new BackgroundJobSettings { RefreshTokenRetentionDays = 7 }),
            NullLogger<PurgeExpiredRefreshTokensJob>.Instance);

        await job.ExecuteAsync(CancellationToken.None);

        Assert.Null(await store.FindByHashAsync("expired-long-ago", CancellationToken.None));
        Assert.NotNull(await store.FindByHashAsync("expired-recently", CancellationToken.None));
        Assert.NotNull(await store.FindByHashAsync("still-valid", CancellationToken.None));
    }

    [Fact]
    public async Task Idempotency_purge_removes_expired_records()
    {
        var store = new InMemoryIdempotencyStore();
        await store.TryBeginAsync(new IdempotencyBeginRequest("s", "k", "h", T0, T0.AddMinutes(1), T0.AddHours(24)), CancellationToken.None);

        var job = new PurgeExpiredIdempotencyRecordsJob(store, new FixedClock(T0.AddHours(25)), NullLogger<PurgeExpiredIdempotencyRecordsJob>.Instance);
        await job.ExecuteAsync(CancellationToken.None);

        Assert.Equal(0, await store.PurgeExpiredAsync(T0.AddHours(25), CancellationToken.None));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ar")]
    public void Every_idempotency_and_payment_error_code_has_a_translation(string culture)
    {
        var codes = new[] { typeof(ErrorCodes.Idempotency), typeof(ErrorCodes.Payment) }
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();
        Assert.NotEmpty(codes);

        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            var localizer = new ResourceMessageLocalizer();
            foreach (var code in codes)
                Assert.NotEqual("missing", localizer.Localize(code, "missing"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
