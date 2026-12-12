namespace Monolith.Application.Common.Constants;

/// <summary>Configuration section paths for options bound in Infrastructure and read by the Api.</summary>
public static class SettingsSections
{
    public const string Jwt = "Auth:Jwt";
    public const string RefreshToken = "Auth:RefreshToken";
    public const string DevUsers = "Auth:Dev";
    public const string Storage = "Storage";
}
