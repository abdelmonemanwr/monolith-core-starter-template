using Microsoft.AspNetCore.WebUtilities;

namespace Monolith.Api.Logging;

/// <summary>
/// Masks secret-bearing query-string values before they reach logs. Bodies and headers are never logged at all
/// (omission beats redaction), so the query string is the only request data that needs masking.
/// </summary>
public static class SensitiveDataRedactor
{
    public const string Mask = "[REDACTED]";

    public static readonly string[] DefaultSensitiveKeys =
    [
        "password", "pwd", "token", "access_token", "refresh_token", "id_token",
        "secret", "client_secret", "api_key", "apikey", "key", "authorization", "code", "signature", "sig"
    ];

    public static HashSet<string> BuildKeySet(IEnumerable<string> extraKeys) =>
        new(DefaultSensitiveKeys.Concat(extraKeys), StringComparer.OrdinalIgnoreCase);

    public static string RedactQuery(QueryString query, HashSet<string> sensitiveKeys)
    {
        if (!query.HasValue || query.Value is null)
            return string.Empty;

        var parts = QueryHelpers.ParseQuery(query.Value).SelectMany(pair =>
            pair.Value.Select(value =>
                $"{Uri.EscapeDataString(pair.Key)}={(sensitiveKeys.Contains(pair.Key) ? Mask : Uri.EscapeDataString(value ?? string.Empty))}"));

        return "?" + string.Join('&', parts);
    }
}
