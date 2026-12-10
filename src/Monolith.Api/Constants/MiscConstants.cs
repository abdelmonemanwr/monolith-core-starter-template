namespace Monolith.Api.Constants;

public static class HttpContextItemKeys
{
    public const string CorrelationId = "Monolith.CorrelationId";
}

public static class ClaimNames
{
    /// <summary>JWT subject; the user id once authentication lands (Part 3).</summary>
    public const string Subject = "sub";

    /// <summary>Hook for multi-tenant setups; unused by the single-tenant template.</summary>
    public const string TenantId = "tenant_id";
}

public static class ConfigurationSections
{
    public const string Localization = "Localization";
    public const string RequestLogging = "RequestLogging";
}

public static class HealthTags
{
    public const string Live = "live";
    public const string Ready = "ready";
}

public static class HttpStatus
{
    /// <summary>Non-standard (nginx) code for "client went away"; logged, never rendered as an error body.</summary>
    public const int ClientClosedRequest = 499;
}
