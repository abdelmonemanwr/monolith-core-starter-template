using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Jobs;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Abstractions.Time;
using Monolith.Application.Common.Settings;

namespace Monolith.Application.Features.Auth.Jobs;

/// <summary>
/// Deletes refresh tokens that expired more than <c>RefreshTokenRetentionDays</c> ago. Only EXPIRED rows are removed:
/// a revoked-but-unexpired token must stay, because presenting it again is how reuse (theft) is detected.
/// </summary>
public sealed class PurgeExpiredRefreshTokensJob(
    IRefreshTokenStore store,
    IDateTimeProvider clock,
    IOptions<BackgroundJobSettings> options,
    ILogger<PurgeExpiredRefreshTokensJob> logger) : IBackgroundJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.UtcNow.AddDays(-options.Value.RefreshTokenRetentionDays);
        var removed = await store.PurgeExpiredAsync(cutoff, cancellationToken);
        logger.LogInformation("Purged {Removed} refresh tokens that expired before {CutoffUtc:O}", removed, cutoff);
    }
}
