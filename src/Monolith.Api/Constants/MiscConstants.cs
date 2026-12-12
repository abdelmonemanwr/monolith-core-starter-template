using Monolith.Domain.Constants;

namespace Monolith.Api.Constants;

public static class HttpContextItemKeys
{
    public const string CorrelationId = "Monolith.CorrelationId";
}

public static class ClaimNames
{
    /// <summary>JWT subject; the user id. Aliases the shared constant so issuer and reader cannot drift.</summary>
    public const string Subject = AppClaimTypes.Subject;

    /// <summary>Hook for multi-tenant setups; unused by the single-tenant template.</summary>
    public const string TenantId = AppClaimTypes.TenantId;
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
