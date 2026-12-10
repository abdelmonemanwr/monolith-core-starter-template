using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Time;

/// <summary>
/// Boundary conversions between UTC (the only thing stored/processed) and a caller's time zone.
/// Accepts IANA (<c>Africa/Cairo</c>) and Windows (<c>Egypt Standard Time</c>) ids. Bad input is a failed
/// <see cref="Result"/> (user-supplied ids are expected to be wrong sometimes); wrong <see cref="DateTimeKind"/> is a bug and throws.
/// </summary>
public interface ITimeZoneService
{
    Result<TimeZoneInfo> Resolve(string timeZoneId);

    /// <summary>UTC instant to the zone's wall-clock time. Returns <see cref="DateTimeOffset"/> so the offset (DST!) is never lost.</summary>
    /// <param name="utc">Must have <see cref="DateTimeKind.Utc"/>.</param>
    /// <param name="timeZoneId">IANA or Windows time zone id.</param>
    Result<DateTimeOffset> ToLocal(DateTime utc, string timeZoneId);

    /// <summary>
    /// Zone wall-clock time to UTC. Non-existent times (DST gap) fail; ambiguous times (DST overlap) resolve to the
    /// standard-time (second) occurrence, which is the .NET convention.
    /// </summary>
    /// <param name="local">Must have <see cref="DateTimeKind.Unspecified"/> (a Utc/Local kind here is always a bug).</param>
    /// <param name="timeZoneId">IANA or Windows time zone id.</param>
    Result<DateTime> ToUtc(DateTime local, string timeZoneId);
}
