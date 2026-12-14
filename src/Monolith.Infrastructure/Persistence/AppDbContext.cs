using Microsoft.EntityFrameworkCore;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Persistence;

/// <summary>Table names in one place (no literals in the mappings or in raw SQL later).</summary>
public static class TableNames
{
    public const string Users = "Users";
    public const string RefreshTokens = "RefreshTokens";
    public const string IdempotencyRecords = "IdempotencyRecords";
}

/// <summary>
/// The single EF Core context. Mappings live in <c>Persistence/Configurations</c> (one class per entity) and are
/// picked up by assembly scan, so a new entity needs a DbSet and a configuration class, nothing else.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        // Every DateTime/DateTime? column is UTC by contract; SQL returns Kind=Unspecified, so stamp it on read.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
}
