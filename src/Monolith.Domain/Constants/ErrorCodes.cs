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

    public static class Auth
    {
        /// <summary>Unknown email and wrong password share this code on purpose (no account enumeration).</summary>
        public const string InvalidCredentials = "auth.invalid_credentials";
        public const string InvalidRefreshToken = "auth.invalid_refresh_token";
        public const string RefreshTokenReused = "auth.refresh_token_reused";
        public const string UnknownProvider = "auth.unknown_provider";
        public const string ExternalAuthenticationFailed = "auth.external_authentication_failed";
        public const string ExternalAccountNotLinked = "auth.external_account_not_linked";
    }

    public static class Storage
    {
        public const string EmptyFile = "storage.empty_file";
        public const string FileTooLarge = "storage.file_too_large";
        public const string ExtensionNotAllowed = "storage.extension_not_allowed";
        public const string ContentTypeMismatch = "storage.content_type_mismatch";
        public const string ContentMismatch = "storage.content_mismatch";
        public const string FileNotFound = "storage.file_not_found";
        public const string InvalidPath = "storage.invalid_path";
    }

    public static class Idempotency
    {
        public const string KeyRequired = "idempotency.key_required";
        public const string KeyInvalid = "idempotency.key_invalid";
        public const string PayloadMismatch = "idempotency.payload_mismatch";
        public const string RequestInProgress = "idempotency.request_in_progress";
    }

    public static class Payment
    {
        public const string InvalidAmount = "payment.invalid_amount";
        public const string InvalidCurrency = "payment.invalid_currency";
        public const string InvalidStatusTransition = "payment.invalid_status_transition";
        public const string GatewayRejected = "payment.gateway_rejected";
        public const string GatewayUnavailable = "payment.gateway_unavailable";
    }
}
