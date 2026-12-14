using Microsoft.Extensions.Logging;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Application.Abstractions.Jobs;
using Monolith.Application.Abstractions.Time;

namespace Monolith.Application.Common.Jobs;

/// <summary>Removes idempotency records past their retention, so the table stays small and old keys become reusable.</summary>
public sealed class PurgeExpiredIdempotencyRecordsJob(
    IIdempotencyStore store,
    IDateTimeProvider clock,
    ILogger<PurgeExpiredIdempotencyRecordsJob> logger) : IBackgroundJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var removed = await store.PurgeExpiredAsync(clock.UtcNow, cancellationToken);
        logger.LogInformation("Purged {Removed} expired idempotency records", removed);
    }
}
