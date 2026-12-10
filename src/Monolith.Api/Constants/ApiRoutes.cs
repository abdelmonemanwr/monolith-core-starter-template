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
}
