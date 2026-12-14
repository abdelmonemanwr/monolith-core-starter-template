using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Monolith.Application.Abstractions.Time;
using Monolith.Domain.Common;

namespace Monolith.Infrastructure.Persistence;

/// <summary>
/// Stamps CreatedAtUtc/UpdatedAtUtc on <see cref="AuditableEntity{TId}"/> rows with ONE instant per save (as the
/// Part 1 remark on AuditableEntity planned). Matches by base type so other entities that merely have a
/// CreatedAtUtc column (e.g. RefreshToken, which sets its own) are never touched.
/// </summary>
internal sealed class AuditableEntityInterceptor(IDateTimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null) return;

        var now = clock.UtcNow;
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified) || !IsAuditable(entry.Entity.GetType()))
                continue;

            var property = entry.State == EntityState.Added
                ? nameof(AuditableEntity<Guid>.CreatedAtUtc)
                : nameof(AuditableEntity<Guid>.UpdatedAtUtc);

            entry.Property(property).CurrentValue = now;
        }
    }

    private static bool IsAuditable(Type type)
    {
        for (var t = type; t is not null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(AuditableEntity<>))
                return true;
        }

        return false;
    }
}
