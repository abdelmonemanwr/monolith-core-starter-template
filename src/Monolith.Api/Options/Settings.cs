namespace Monolith.Api.Options;

/// <summary>Bound from <c>Localization</c>.</summary>
public sealed class LocalizationSettings
{
    public string DefaultCulture { get; set; } = "en";

    // No default values for collections: the configuration binder APPENDS to existing arrays/lists, so a default
    // of ["en","ar"] plus the same values in appsettings would yield duplicates.
    public string[] SupportedCultures { get; set; } = [];

    public static bool IsValid(LocalizationSettings settings) =>
        settings.SupportedCultures.Length > 0
        && settings.SupportedCultures.Contains(settings.DefaultCulture, StringComparer.OrdinalIgnoreCase);
}

/// <summary>Bound from <c>RequestLogging</c>.</summary>
public sealed class RequestLoggingSettings
{
    /// <summary>Requests slower than this are logged at Warning instead of Information.</summary>
    public int SlowRequestThresholdMs { get; set; } = 1000;

    /// <summary>Extra query-string keys to mask, added to the built-in list (see <c>SensitiveDataRedactor</c>).</summary>
    public string[] SensitiveQueryKeys { get; set; } = [];
}
