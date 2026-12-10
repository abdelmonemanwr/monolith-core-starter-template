namespace Monolith.Domain.Time;

/// <summary>
/// Guards the "UTC everywhere internally" rule at the points where a <see cref="DateTime"/> crosses into the domain.
/// </summary>
/// <remarks>
/// <see cref="DateTime"/> carries a <see cref="DateTimeKind"/> that is easy to lose (EF/ADO.NET return
/// <see cref="DateTimeKind.Unspecified"/>). Silently "assuming" a kind is how off-by-N-hours bugs ship, so the
/// default helper is strict and the lenient one is explicitly named for the persistence boundary.
/// </remarks>
public static class UtcDateTime
{
    /// <summary>True when the value is explicitly marked UTC.</summary>
    public static bool IsUtc(DateTime value) => value.Kind == DateTimeKind.Utc;

    /// <summary>
    /// Returns the value if it is <see cref="DateTimeKind.Utc"/>; throws otherwise.
    /// <see cref="DateTimeKind.Local"/> is rejected too: converting it depends on the server's zone, which must never
    /// influence domain state.
    /// </summary>
    public static DateTime EnsureUtc(DateTime value, string? paramName = null) =>
        IsUtc(value)
            ? value
            : throw new ArgumentException(
                $"DateTime must have Kind=Utc but was {value.Kind}. Convert at the boundary using an explicit time zone.",
                paramName ?? nameof(value));

    /// <summary>
    /// Stamps <see cref="DateTimeKind.Utc"/> on an <see cref="DateTimeKind.Unspecified"/> value read from storage
    /// (e.g. SQL Server <c>datetime2</c>) without shifting the ticks. Use ONLY where the column is known to hold UTC.
    /// </summary>
    public static DateTime SpecifyUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => throw new ArgumentException("Local DateTime cannot be reinterpreted as UTC.", nameof(value))
    };

    /// <summary>Normalizes an offset-aware value to a UTC <see cref="DateTime"/> (the offset is applied, not discarded).</summary>
    public static DateTime FromOffset(DateTimeOffset value) => value.UtcDateTime;
}
