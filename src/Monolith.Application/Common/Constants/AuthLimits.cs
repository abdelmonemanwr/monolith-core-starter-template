namespace Monolith.Application.Common.Constants;

/// <summary>Input length caps. They bound hashing/parsing work on hostile input, not just storage size.</summary>
public static class AuthLimits
{
    public const int EmailMaxLength = 256;
    public const int PasswordMaxLength = 256;
    public const int RefreshTokenMaxLength = 512;
    public const int ProviderMaxLength = 64;
    public const int ExternalCredentialMaxLength = 4096;
}
