using Monolith.Api.Contracts.Responses;
using Monolith.Domain.Constants;
using Monolith.Domain.Exceptions;
using Monolith.Domain.Results;

namespace Monolith.Api.Errors;

public readonly record struct ExceptionMapping(int StatusCode, Error Error);

/// <summary>Single place deciding which exception becomes which status/error. Unknown exceptions never leak their message.</summary>
public static class ExceptionMapper
{
    public static ExceptionMapping Map(Exception exception) => exception switch
    {
        DomainException domain => new(ApiResponseFactory.StatusCodeFor(domain.Error.Type), domain.Error),

        // Kestrel/MVC parse failures (oversized body, bad chunking...) carry the right 4xx themselves.
        BadHttpRequestException bad => new(bad.StatusCode, HttpErrors.FromStatusCode(bad.StatusCode)),

        _ => new(StatusCodes.Status500InternalServerError,
            Error.Failure(ErrorCodes.General.Unexpected, "An unexpected error occurred."))
    };
}
