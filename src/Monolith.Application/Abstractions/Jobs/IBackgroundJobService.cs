namespace Monolith.Application.Abstractions.Jobs;

/// <summary>A unit of background work. Created per run in its own DI scope, so it may take scoped dependencies (stores, DbContext).</summary>
public interface IBackgroundJob
{
    Task ExecuteAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Job with input. Keep <typeparamref name="TArgs"/> small and serializable (ids, not entities): a durable provider
/// (Hangfire, Quartz) persists it, and the in-process provider's contract must stay compatible with that.
/// </summary>
public interface IBackgroundJob<in TArgs>
{
    Task ExecuteAsync(TArgs args, CancellationToken cancellationToken);
}

/// <summary>
/// How business code schedules background work, without knowing the engine. The template ships an in-process
/// implementation; a Hangfire/Quartz adapter replaces it by implementing this interface.
/// </summary>
public interface IBackgroundJobService
{
    /// <summary>Fire-and-forget. Returns the job id (for logs).</summary>
    string Enqueue<TJob>() where TJob : class, IBackgroundJob;

    string Enqueue<TJob, TArgs>(TArgs args) where TJob : class, IBackgroundJob<TArgs>;

    /// <summary>Runs <typeparamref name="TJob"/> every <paramref name="interval"/>; calling again with the same id updates it. At most one instance of a recurring job runs at a time.</summary>
    void AddOrUpdateRecurring<TJob>(string jobId, TimeSpan interval) where TJob : class, IBackgroundJob;

    /// <returns>True when a recurring job with that id existed.</returns>
    bool RemoveRecurring(string jobId);
}
