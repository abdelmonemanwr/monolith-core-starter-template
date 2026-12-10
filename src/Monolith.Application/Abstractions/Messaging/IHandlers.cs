using Monolith.Domain.Results;

namespace Monolith.Application.Abstractions.Messaging;

// Handlers return Result/Result<T> so expected failures are explicit in the signature.
// No mediator library on purpose: it keeps Part 1 dependency-free (MediatR is commercial from v13+), and
// pipeline behaviors (validation, logging, idempotency) can be added later as decorators over these interfaces.

public interface ICommandHandler<in TCommand> where TCommand : ICommand
{
    Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResponse> where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TResponse> where TQuery : IQuery<TResponse>
{
    Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
