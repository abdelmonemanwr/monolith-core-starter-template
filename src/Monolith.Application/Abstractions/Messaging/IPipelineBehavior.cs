using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Messaging;

/// <summary>
/// Cross-cutting step wrapped around every command/query handler (telemetry, logging, validation, idempotency...).
/// Behaviors run in registration order (first registered = outermost) and either call <c>next</c> or
/// short-circuit with a failed result.
/// </summary>
/// <typeparam name="TRequest">The command/query type.</typeparam>
/// <typeparam name="TResult"><see cref="Result"/> or <c>Result&lt;T&gt;</c>; the factory constraint lets a behavior short-circuit without reflection.</typeparam>
public interface IPipelineBehavior<TRequest, TResult> where TResult : Result, IFailureFactory<TResult>
{
    Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken);
}
