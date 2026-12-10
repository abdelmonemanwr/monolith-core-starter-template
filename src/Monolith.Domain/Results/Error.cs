namespace Monolith.Domain.Results;

/// <summary>An expected, modelled failure (as opposed to an exceptional one).</summary>
/// <param name="Code">Stable code from <see cref="Constants.ErrorCodes"/> or a feature-specific class.</param>
/// <param name="Description">Default (non-localized) description; the Api layer localizes it by <paramref name="Code"/>.</param>
/// <param name="Type">Failure category used for transport mapping.</param>
/// <param name="Details">Optional field-level problems (validation). Null for everything else.</param>
public sealed record Error(string Code, string Description, ErrorType Type, IReadOnlyList<ErrorDetail>? Details = null)
{
    /// <summary>Sentinel for success; lets <see cref="Result"/> keep a non-nullable <c>Error</c> property.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);
    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);

    /// <summary>Validation failure carrying per-field details.</summary>
    public static Error Validation(string code, string description, IReadOnlyList<ErrorDetail> details) =>
        new(code, description, ErrorType.Validation, details);

    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);
}
