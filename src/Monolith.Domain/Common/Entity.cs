namespace Monolith.Domain.Common;

/// <summary>Base entity: identity-based equality plus a buffer for domain events raised by the aggregate.</summary>
/// <typeparam name="TId">Identifier type (Guid, long, strongly-typed id...).</typeparam>
public abstract class Entity<TId> : IEquatable<Entity<TId>> where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity(TId id) => Id = id;

    /// <summary>Parameterless constructor for ORM materialization only.</summary>
    protected Entity() => Id = default!;

    public TId Id { get; protected init; }

    /// <summary>Events raised since the last dispatch. Infrastructure drains and clears them when persisting.</summary>
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    // Two entities are the same thing if they are the same type with the same id, regardless of state.
    public bool Equals(Entity<TId>? other) =>
        other is not null && GetType() == other.GetType() && EqualityComparer<TId>.Default.Equals(Id, other.Id);

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => Equals(left, right);

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !Equals(left, right);
}
