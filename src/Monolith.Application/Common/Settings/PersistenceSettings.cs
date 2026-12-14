namespace Monolith.Application.Common.Settings;

/// <summary>Values start at 1 (convention); the in-memory provider is for tests/quick demos only: nothing survives a restart.</summary>
public enum PersistenceProvider
{
    InMemory = 1,
    SqlServer = 2
}

/// <summary>Bound from <c>Persistence</c>. The connection string lives in <c>ConnectionStrings:Default</c> (a secret).</summary>
public sealed class PersistenceSettings
{
    private const int MaxCommandTimeoutSeconds = 600;

    public PersistenceProvider Provider { get; set; } = PersistenceProvider.InMemory;

    public int CommandTimeoutSeconds { get; set; } = 30;

    /// <summary>Runs pending EF migrations at startup. Development convenience only: production applies migrations in the deployment pipeline.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    public static bool IsValid(PersistenceSettings settings) =>
        Enum.IsDefined(settings.Provider) && settings.CommandTimeoutSeconds is > 0 and <= MaxCommandTimeoutSeconds;
}

/// <summary>Bound from <c>Idempotency</c>.</summary>
public sealed class IdempotencySettings
{
    private const int MaxRetentionHours = 24 * 7;
    private const int MinLockSeconds = 5;
    private const int MaxLockSeconds = 600;

    /// <summary>How long a key is remembered. Must exceed the longest realistic client retry window.</summary>
    public int RetentionHours { get; set; } = 24;

    /// <summary>
    /// How long an unfinished attempt blocks retries before it is assumed crashed and taken over. Must exceed the
    /// slowest handler, or a slow-but-alive request could be run twice.
    /// </summary>
    public int LockTimeoutSeconds { get; set; } = 60;

    public static bool IsValid(IdempotencySettings settings) =>
        settings.RetentionHours is > 0 and <= MaxRetentionHours
        && settings.LockTimeoutSeconds is >= MinLockSeconds and <= MaxLockSeconds;
}

/// <summary>Bound from <c>BackgroundJobs</c>.</summary>
public sealed class BackgroundJobSettings
{
    /// <summary>Kill switch (e.g. API-only nodes in a scaled-out deployment). When false, nothing runs and <c>Enqueue</c> throws.</summary>
    public bool Enabled { get; set; } = true;

    public int WorkerCount { get; set; } = 2;

    /// <summary>Bounded so a producer bug cannot grow memory without limit; a full queue makes <c>Enqueue</c> throw.</summary>
    public int QueueCapacity { get; set; } = 1000;

    /// <summary>How often the scheduler checks for due recurring jobs.</summary>
    public int SchedulerPollSeconds { get; set; } = 5;

    public int RefreshTokenPurgeIntervalMinutes { get; set; } = 60;

    /// <summary>
    /// Expired tokens are kept this long before deletion. Reuse detection needs the retired row only while the token
    /// could still be presented, so anything long expired is safe to drop; the grace keeps recent history for support.
    /// </summary>
    public int RefreshTokenRetentionDays { get; set; } = 7;

    public int IdempotencyPurgeIntervalMinutes { get; set; } = 60;

    public static bool IsValid(BackgroundJobSettings s) =>
        s.WorkerCount is >= 1 and <= 16
        && s.QueueCapacity is >= 1 and <= 100_000
        && s.SchedulerPollSeconds is >= 1 and <= 60
        && s.RefreshTokenPurgeIntervalMinutes >= 1
        && s.RefreshTokenRetentionDays is >= 0 and <= 365
        && s.IdempotencyPurgeIntervalMinutes >= 1;
}
