namespace Monolith.Api.Contracts.Responses;

/// <summary>
/// Uniform envelope for every API response, success or failure, so clients have exactly one shape to parse.
/// <see cref="TraceId"/> lets support correlate a client report with server logs.
/// </summary>
public sealed record ApiResponse<T>(
    bool Success,
    string? Message,
    T? Data,
    IReadOnlyList<ApiError> Errors,
    string TraceId,
    DateTime TimestampUtc);

/// <summary>
/// Factory for <see cref="ApiResponse{T}"/>. Trace id and timestamp are passed in (not read from static state)
/// so the envelope stays a pure, testable value.
/// </summary>
public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string traceId, DateTime timestampUtc, string? message = null) =>
        new(true, message, data, [], traceId, timestampUtc);

    /// <summary>Success without a payload (e.g. a command that returns nothing).</summary>
    public static ApiResponse<object> OkEmpty(string traceId, DateTime timestampUtc, string? message = null) =>
        new(true, message, null, [], traceId, timestampUtc);

    public static ApiResponse<object> Fail(
        IReadOnlyList<ApiError> errors, string traceId, DateTime timestampUtc, string? message = null) =>
        new(false, message, null, errors, traceId, timestampUtc);
}
