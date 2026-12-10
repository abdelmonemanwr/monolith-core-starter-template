using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Validation;

/// <summary>
/// Validates a command/query before its handler runs. Zero or many validators may exist per request; they are
/// auto-registered by <c>AddCqrsFromAssembly</c>. Async so a rule may hit storage (e.g. uniqueness).
/// </summary>
public interface IValidator<TRequest>
{
    /// <returns>Empty list when valid; otherwise one <see cref="ErrorDetail"/> per problem.</returns>
    Task<IReadOnlyList<ErrorDetail>> ValidateAsync(TRequest request, CancellationToken cancellationToken);
}
