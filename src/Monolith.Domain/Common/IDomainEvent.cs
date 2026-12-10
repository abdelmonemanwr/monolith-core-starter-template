namespace Monolith.Domain.Common;

/// <summary>Something that happened in the domain, named in the past tense (e.g. <c>OrderPlaced</c>).</summary>
public interface IDomainEvent
{
    /// <summary>Unique, time-ordered id; consumers use it to de-duplicate (at-least-once delivery).</summary>
    Guid EventId { get; }

    /// <summary>When it happened, always UTC.</summary>
    DateTime OccurredOnUtc { get; }
}

/// <summary>Base record for domain events.</summary>
public abstract record DomainEvent : IDomainEvent
{
    /// <param name="occurredOnUtc">
    /// Supplied by the caller (from <c>IDateTimeProvider</c>) rather than read from the system clock here:
    /// the Domain stays deterministic and testable.
    /// </param>
    protected DomainEvent(DateTime occurredOnUtc) =>
        OccurredOnUtc = Time.UtcDateTime.EnsureUtc(occurredOnUtc, nameof(occurredOnUtc));

    // Version 7 GUIDs sort by creation time, which keeps outbox/event tables index-friendly.
    public Guid EventId { get; } = Guid.CreateVersion7();

    public DateTime OccurredOnUtc { get; }
}
