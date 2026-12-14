using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Monolith.Application.Abstractions.Idempotency;
using Monolith.Domain.Security;

namespace Monolith.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    private const int EmailMaxLength = 256;
    private const int ListMaxLength = 1024;

    // Roles/permissions are small string lists: one delimited column beats two join tables for a starter template.
    // The comparer is required so EF notices changes inside the list.
    private static readonly ValueConverter<IReadOnlyList<string>, string> ListConverter = new(
        list => string.Join(",", list),
        text => text.Split(",", StringSplitOptions.RemoveEmptyEntries));

    private static readonly ValueComparer<IReadOnlyList<string>> ListComparer = new(
        (a, b) => a!.SequenceEqual(b!),
        list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
        list => list.ToArray());

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(TableNames.Users);
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Ignore(u => u.DomainEvents);

        builder.Property(u => u.Email).HasMaxLength(EmailMaxLength).IsRequired();
        builder.Property(u => u.NormalizedEmail).HasMaxLength(EmailMaxLength).IsRequired();
        builder.HasIndex(u => u.NormalizedEmail).IsUnique();

        builder.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired();

        builder.Property(u => u.Roles).HasMaxLength(ListMaxLength).HasConversion(ListConverter, ListComparer);
        builder.Property(u => u.Permissions).HasMaxLength(ListMaxLength).HasConversion(ListConverter, ListComparer);
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable(TableNames.RefreshTokens);
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Ignore(t => t.DomainEvents);

        builder.Property(t => t.UserId).HasMaxLength(64).IsRequired();
        builder.Property(t => t.TokenHash).HasMaxLength(64).IsRequired(); // hex SHA-256

        // Lookup path of every refresh; uniqueness also guarantees two tokens can never share a hash.
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.FamilyId);
        builder.HasIndex(t => t.ExpiresAtUtc); // purge job
    }
}

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable(TableNames.IdempotencyRecords);

        // The composite primary key IS the atomic "first writer wins" guarantee TryBeginAsync relies on.
        // Column sizes keep the clustered key under SQL Server's 900-byte limit.
        builder.HasKey(r => new { r.Scope, r.Key });
        builder.Property(r => r.Scope).HasMaxLength(IdempotencyKeyRules.ScopeMaxLength);
        builder.Property(r => r.Key).HasMaxLength(IdempotencyKeyRules.KeyMaxLength);
        builder.Property(r => r.RequestHash).HasMaxLength(64).IsRequired();

        builder.HasIndex(r => r.ExpiresAtUtc); // purge job
    }
}
