using Monolith.Domain.Results;

namespace Monolith.Domain.Exceptions;

/// <summary>
/// For invariant violations deep inside aggregates/value objects where returning a <see cref="Result"/> is impractical
/// (constructors, property setters). The <see cref="Error"/> category drives the HTTP status, so a domain "not found"
/// or "conflict" still maps to 404/409 instead of a blanket 500.
/// </summary>
/// <remarks>Prefer returning <see cref="Result"/> from handlers; use this only where a value cannot be returned.</remarks>
public sealed class DomainException(Error error) : Exception(error.Description)
{
    public Error Error { get; } = error;
}
