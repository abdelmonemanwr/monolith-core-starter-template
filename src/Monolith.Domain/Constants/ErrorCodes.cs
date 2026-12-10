namespace Monolith.Domain.Constants;

/// <summary>
/// Stable, machine-readable error codes. Clients branch on these, never on message text (messages are localized).
/// Convention: <c>area.reason</c>, lower-case. Feature areas add their own nested classes next to <see cref="General"/>.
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
    }
}
