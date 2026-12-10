using System.Text.Json;
using Monolith.Application.Abstractions.Localization;
using Monolith.Application.Abstractions.Time;
using Monolith.Domain.Results;

namespace Monolith.Api.Contracts.Responses;

/// <summary>
/// Builds every envelope (controllers, exception middleware, status-code pages, model-state errors) so localization,
/// field naming and error-type-to-status mapping exist in exactly one place.
/// </summary>
public sealed class ApiResponseFactory(IDateTimeProvider clock, IMessageLocalizer localizer)
{
    public ApiResponse<T> Success<T>(T data, string traceId, string? message = null) =>
        ApiResponse.Ok(data, traceId, clock.UtcNow, message);

    public ApiResponse<object> SuccessEmpty(string traceId, string? message = null) =>
        ApiResponse.OkEmpty(traceId, clock.UtcNow, message);

    public ApiResponse<object> Failure(Error error, string traceId)
    {
        // The error code is the resource key; codes without a translation keep their default description.
        var message = localizer.Localize(error.Code, error.Description);

        IReadOnlyList<ApiError> errors = error.Details is { Count: > 0 } details
            ? details.Select(ToApiError).ToList()
            : [new ApiError(error.Code, message)];

        return ApiResponse.Fail(errors, traceId, clock.UtcNow, message);
    }

    public static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };

    private ApiError ToApiError(ErrorDetail detail) =>
        new(detail.Code,
            localizer.Localize(detail.Code, detail.Description, detail.Arguments),
            ToCamelCasePath(detail.Field));

    // JsonNamingPolicy only lower-cases the first char of the whole string, so "Address.Street" needs per-segment handling.
    private static string? ToCamelCasePath(string field) =>
        string.IsNullOrEmpty(field)
            ? null
            : string.Join('.', field.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}
