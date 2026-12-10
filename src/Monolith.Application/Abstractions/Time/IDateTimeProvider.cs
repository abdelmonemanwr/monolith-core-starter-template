namespace Monolith.Application.Abstractions.Time;

/// <summary>
/// The only sanctioned source of "now". Application/Domain code must not call <c>DateTime.UtcNow</c> directly,
/// otherwise time-dependent logic (expiry, token lifetimes, idempotency windows) cannot be tested deterministically.
/// </summary>
public interface IDateTimeProvider
{
    /// <summary>Current instant as a <see cref="DateTime"/> with <see cref="DateTimeKind.Utc"/>.</summary>
    DateTime UtcNow { get; }

    /// <summary>Current UTC calendar date. This is the UTC date, not the user's local date; use the time zone service (Part 2) for that.</summary>
    DateOnly UtcToday { get; }
}
