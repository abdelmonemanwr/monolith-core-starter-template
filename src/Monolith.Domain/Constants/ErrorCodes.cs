namespace Monolith.Domain.Constants;

/// <summary>
/// Stable, machine-readable error codes. Clients branch on these, never on message text (messages are localized).
/// Convention: <c>area.reason</c>, lower-case. The code doubles as the localization resource key, so a code with a
/// resource entry gets a localized message and any other code falls back to its default description.
/// </summary>
public static class ErrorCodes
{
    public static class General
    {
        public const string Unexpected = "general.unexpected";
        public const string Validation = "general.validation";
        public const string NotFound = "general.not_found";
        public const string Conflict = "general.conflict";
        public const string Unauthorized = "general.unauthorized";
        public const string Forbidden = "general.forbidden";
        public const string MalformedRequest = "general.malformed_request";
        public const string MethodNotAllowed = "general.method_not_allowed";
        public const string UnsupportedMediaType = "general.unsupported_media_type";
    }

    /// <summary>Per-field validation codes (<see cref="Results.ErrorDetail"/>).</summary>
    public static class Validation
    {
        /// <summary>Generic "field is invalid" from model binding. Intentionally has NO resource entry so the framework's specific message is kept.</summary>
        public const string Invalid = "validation.invalid";
        public const string Required = "validation.required";
        public const string MaxLength = "validation.max_length";
    }

    public static class Time
    {
        public const string UnknownTimeZone = "time.unknown_time_zone";
        public const string InvalidLocalTime = "time.invalid_local_time";
    }
}
