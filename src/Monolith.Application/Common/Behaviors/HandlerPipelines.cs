using Monolith.Application.Abstractions.Messaging;
using Monolith.Domain.Results;

namespace Monolith.Application.Common.Behaviors;

/// <summary>Folds behaviors around the handler: first registered ends up outermost.</summary>
internal static class PipelineExecutor
{
    public static Task<TResult> ExecuteAsync<TRequest, TResult>(
        IEnumerable<IPipelineBehavior<TRequest, TResult>> behaviors,
        TRequest request,
        Func<Task<TResult>> handler,
        CancellationToken cancellationToken)
        where TResult : Result, IFailureFactory<TResult>
    {
        var chain = behaviors.ToArray();
        var next = handler;

        for (var i = chain.Length - 1; i >= 0; i--)
        {
            var behavior = chain[i];
            var inner = next;
            next = () => behavior.HandleAsync(request, inner, cancellationToken);
        }

        return next();
    }
}

// Decorators (one per handler shape) keep controllers/templates injecting plain ICommandHandler/IQueryHandler:
// the pipeline is applied by the container, so nothing in a feature references it. Public constructors are required
// by ActivatorUtilities even though the types are internal.

internal sealed class CommandPipeline<TCommand>(
    ICommandHandler<TCommand> inner,
    IEnumerable<IPipelineBehavior<TCommand, Result>> behaviors) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        PipelineExecutor.ExecuteAsync(behaviors, command, () => inner.HandleAsync(command, cancellationToken), cancellationToken);
}

internal sealed class CommandPipeline<TCommand, TResponse>(
    ICommandHandler<TCommand, TResponse> inner,
    IEnumerable<IPipelineBehavior<TCommand, Result<TResponse>>> behaviors) : ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    public Task<Result<TResponse>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        PipelineExecutor.ExecuteAsync(behaviors, command, () => inner.HandleAsync(command, cancellationToken), cancellationToken);
}

internal sealed class QueryPipeline<TQuery, TResponse>(
    IQueryHandler<TQuery, TResponse> inner,
    IEnumerable<IPipelineBehavior<TQuery, Result<TResponse>>> behaviors) : IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>
{
    public Task<Result<TResponse>> HandleAsync(TQuery query, CancellationToken cancellationToken) =>
        PipelineExecutor.ExecuteAsync(behaviors, query, () => inner.HandleAsync(query, cancellationToken), cancellationToken);
}
