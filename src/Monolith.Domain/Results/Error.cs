namespace Monolith.Domain.Results;

/// <summary>An expected, modelled failure (as opposed to an exceptional one).</summary>
/// <param name="Code">Stable code from <see cref="Constants.ErrorCodes"/> or a feature-specific class.</param>
/// <param name="Description">Default (non-localized) description; localization is layered on in a later part.</param>
/// <param name="Type">Failure category used for transport mapping.</param>
public sealed record Error(string Code, string Description, ErrorType Type)
{
    /// <summary>Sentinel for success; lets <see cref="Result"/> keep a non-nullable <c>Error</c> property.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.None);

    public static Error Failure(string code, string description) => new(code, description, ErrorType.Failure);
    public static Error Validation(string code, string description) => new(code, description, ErrorType.Validation);
    public static Error NotFound(string code, string description) => new(code, description, ErrorType.NotFound);
    public static Error Conflict(string code, string description) => new(code, description, ErrorType.Conflict);
    public static Error Unauthorized(string code, string description) => new(code, description, ErrorType.Unauthorized);
    public static Error Forbidden(string code, string description) => new(code, description, ErrorType.Forbidden);
}
