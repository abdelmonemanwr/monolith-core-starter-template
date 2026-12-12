using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Application.Features.Auth;

public static class AuthErrors
{
    public static readonly Error InvalidCredentials =
        Error.Unauthorized(ErrorCodes.Auth.InvalidCredentials, "Invalid email or password.");

    public static readonly Error InvalidRefreshToken =
        Error.Unauthorized(ErrorCodes.Auth.InvalidRefreshToken, "The refresh token is invalid or has expired.");

    public static readonly Error RefreshTokenReused =
        Error.Unauthorized(ErrorCodes.Auth.RefreshTokenReused, "The refresh token was already used. The session has been revoked; sign in again.");

    // Does not echo the requested provider name: it is user input.
    public static readonly Error UnknownProvider =
        Error.Validation(ErrorCodes.Auth.UnknownProvider, "The external sign-in provider is not supported.");

    public static readonly Error ExternalAuthenticationFailed =
        Error.Unauthorized(ErrorCodes.Auth.ExternalAuthenticationFailed, "External authentication failed.");

    public static readonly Error ExternalAccountNotLinked =
        Error.Forbidden(ErrorCodes.Auth.ExternalAccountNotLinked, "No local account is linked to this external identity.");
}
