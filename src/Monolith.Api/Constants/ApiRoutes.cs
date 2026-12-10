namespace Monolith.Api.Constants;

/// <summary>Route templates in one place so versioning changes and renames are a one-line edit.</summary>
public static class ApiRoutes
{
    public const string Base = "api/v1";

    public static class SystemInfo
    {
        public const string Controller = Base + "/system";
        public const string Ping = "ping";
    }

    /// <summary>Probe endpoints sit outside the versioned API and outside the envelope (orchestrators expect plain status codes).</summary>
    public static class Health
    {
        public const string Base = "health";
        public const string Live = Base + "/live";
        public const string Ready = Base + "/ready";
    }
}
