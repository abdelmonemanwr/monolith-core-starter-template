namespace Monolith.Application.Common.Constants;

/// <summary>Configuration section paths for options bound in Infrastructure and read by the Api.</summary>
public static class SettingsSections
{
    public const string Jwt = "Auth:Jwt";
    public const string RefreshToken = "Auth:RefreshToken";
    public const string DevUsers = "Auth:Dev";
    public const string Storage = "Storage";
    public const string Persistence = "Persistence";
    public const string Idempotency = "Idempotency";
    public const string BackgroundJobs = "BackgroundJobs";
}
