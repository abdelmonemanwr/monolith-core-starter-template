using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Time;

public static class TimeErrors
{
    public static Error UnknownTimeZone(string timeZoneId) =>
        Error.Validation(ErrorCodes.Time.UnknownTimeZone, $"Time zone '{timeZoneId}' is not recognized.");

    public static readonly Error InvalidLocalTime =
        Error.Validation(ErrorCodes.Time.InvalidLocalTime, "The local time does not exist in the given time zone (DST gap).");
}
