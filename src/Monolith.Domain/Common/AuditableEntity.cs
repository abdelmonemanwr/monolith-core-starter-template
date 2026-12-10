using Monolith.Domain.Time;

namespace Monolith.Domain.Common;

/// <summary>Entity with UTC creation/modification stamps.</summary>
/// <remarks>
/// Stamps are set through methods taking an explicit instant, not by reading the clock, so the persistence layer
/// (SaveChanges interceptor, added in a later part) can stamp every entity in a unit of work with one consistent time.
/// </remarks>
public abstract class AuditableEntity<TId> : Entity<TId> where TId : notnull
{
    protected AuditableEntity(TId id) : base(id) { }

    /// <summary>Parameterless constructor for ORM materialization only.</summary>
    protected AuditableEntity() { }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public void StampCreated(DateTime utcNow) => CreatedAtUtc = UtcDateTime.EnsureUtc(utcNow, nameof(utcNow));

    public void StampUpdated(DateTime utcNow) => UpdatedAtUtc = UtcDateTime.EnsureUtc(utcNow, nameof(utcNow));
}
