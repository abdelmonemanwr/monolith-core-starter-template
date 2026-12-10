using System.Collections.Concurrent;
using Monolith.Application.Abstractions.Time;
using Monolith.Domain.Results;
using Monolith.Domain.Time;

namespace Monolith.Infrastructure.Time;

/// <summary>
/// <see cref="ITimeZoneService"/> over <see cref="TimeZoneInfo"/>. Accepts IANA and Windows ids on any OS:
/// .NET converts between the two via ICU, so on Linux images the tzdata + ICU packages must be installed
/// (not the case with <c>InvariantGlobalization=true</c>, which only supports ids native to the OS).
/// </summary>
internal sealed class TimeZoneService : ITimeZoneService
{
    // Longest real id is ~40 chars ("Argentina/ComodRivadavia" style); the cap bounds work on hostile input.
    private const int MaxIdLength = 64;

    // Only successful lookups are cached: caching failures would let a client grow the dictionary with junk ids.
    private readonly ConcurrentDictionary<string, TimeZoneInfo> _cache = new(StringComparer.Ordinal);

    public Result<TimeZoneInfo> Resolve(string timeZoneId)
    {
        if (!IsPlausibleId(timeZoneId))
            return Result.Failure<TimeZoneInfo>(TimeErrors.UnknownTimeZone(timeZoneId));

        if (_cache.TryGetValue(timeZoneId, out var cached))
            return cached;

        var zone = Find(timeZoneId)
                   ?? (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId) ? Find(windowsId) : null)
                   ?? (TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out var ianaId) ? Find(ianaId) : null);

        if (zone is null)
            return Result.Failure<TimeZoneInfo>(TimeErrors.UnknownTimeZone(timeZoneId));

        _cache[timeZoneId] = zone;
        return zone;
    }

    public Result<DateTimeOffset> ToLocal(DateTime utc, string timeZoneId)
    {
        UtcDateTime.EnsureUtc(utc, nameof(utc));

        var resolved = Resolve(timeZoneId);
        if (resolved.IsFailure)
            return Result.Failure<DateTimeOffset>(resolved.Error);

        return TimeZoneInfo.ConvertTime(new DateTimeOffset(utc), resolved.Value);
    }

    public Result<DateTime> ToUtc(DateTime local, string timeZoneId)
    {
        if (local.Kind != DateTimeKind.Unspecified)
            throw new ArgumentException(
                $"Local wall-clock time must have Kind=Unspecified but was {local.Kind}.", nameof(local));

        var resolved = Resolve(timeZoneId);
        if (resolved.IsFailure)
            return Result.Failure<DateTime>(resolved.Error);

        var zone = resolved.Value;
        return zone.IsInvalidTime(local)
            ? Result.Failure<DateTime>(TimeErrors.InvalidLocalTime)
            : TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

    private static TimeZoneInfo? Find(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
        catch (InvalidTimeZoneException)
        {
            return null;
        }
    }

    /// <summary>Cheap allow-list before touching the OS (the id can map to a file path on Linux).</summary>
    private static bool IsPlausibleId(string? id) =>
        !string.IsNullOrWhiteSpace(id)
        && id.Length <= MaxIdLength
        && !id.Contains("..", StringComparison.Ordinal)
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '/' or '_' or '-' or '+' or '.' or '(' or ')');
}
