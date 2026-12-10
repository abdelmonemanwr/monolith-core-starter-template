using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.Api.Errors;

/// <summary>Translates bare HTTP status codes (no body produced by the pipeline) into modelled errors.</summary>
public static class HttpErrors
{
    public static Error FromStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status401Unauthorized => Error.Unauthorized(ErrorCodes.General.Unauthorized, "Authentication is required to access this resource."),
        StatusCodes.Status403Forbidden => Error.Forbidden(ErrorCodes.General.Forbidden, "You do not have permission to perform this action."),
        StatusCodes.Status404NotFound => Error.NotFound(ErrorCodes.General.NotFound, "The requested resource was not found."),
        StatusCodes.Status405MethodNotAllowed => Error.Failure(ErrorCodes.General.MethodNotAllowed, "The HTTP method is not allowed for this resource."),
        StatusCodes.Status415UnsupportedMediaType => Error.Failure(ErrorCodes.General.UnsupportedMediaType, "The request content type is not supported."),
        >= 400 and < 500 => Error.Failure(ErrorCodes.General.MalformedRequest, "The request is malformed or invalid."),
        _ => Error.Failure(ErrorCodes.General.Unexpected, "An unexpected error occurred.")
    };
}
