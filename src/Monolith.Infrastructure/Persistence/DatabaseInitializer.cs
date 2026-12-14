using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Monolith.Application.Abstractions.Security;
using Monolith.Application.Common.Settings;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Persistence;

/// <summary>
/// Startup tasks for the SQL provider: optionally apply migrations (dev convenience) and create the development users
/// from <c>Auth:Dev:Users</c> that Part 3 seeded in memory, so the user-secrets workflow keeps working.
/// Seeding only CREATES missing users (matched by email); it never overwrites an existing password or roles.
/// </summary>
internal sealed class DatabaseInitializer(
    IServiceScopeFactory scopes,
    IOptions<PersistenceSettings> persistence,
    IOptions<DevUsersSettings> devUsers,
    IPasswordHasher hasher,
    ILogger<DatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (persistence.Value.ApplyMigrationsOnStartup)
        {
            logger.LogInformation("Applying pending database migrations");
            await db.Database.MigrateAsync(cancellationToken);
        }

        var added = 0;
        foreach (var seed in devUsers.Value.Users)
        {
            // Same fail-fast rule as the Part 3 in-memory directory: no half-filled secrets.
            if (string.IsNullOrWhiteSpace(seed.Email) || string.IsNullOrWhiteSpace(seed.Password))
                throw new InvalidOperationException("Each Auth:Dev:Users entry needs both Email and Password.");

            var normalized = User.NormalizeEmail(seed.Email);
            if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized, cancellationToken))
                continue;

            db.Users.Add(User.Create(Guid.CreateVersion7(), seed.Email, hasher.Hash(seed.Password), seed.Roles, seed.Permissions));
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation("Seeded {Count} development users", added);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
