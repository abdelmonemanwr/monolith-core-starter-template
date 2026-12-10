using Microsoft.Extensions.DependencyInjection;
using Monolith.Application;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Behaviors;
using Monolith.Domain.Constants;
using Monolith.Domain.Results;

namespace Monolith.UnitTests.Application;

public sealed record CreateWidgetCommand(string Name) : ICommand<Guid>;

public sealed record GetWidgetQuery(Guid Id) : IQuery<string>;

public sealed class CallTrace
{
    public List<string> Calls { get; } = [];
}

public sealed class CreateWidgetHandler(CallTrace trace) : ICommandHandler<CreateWidgetCommand, Guid>
{
    public Task<Result<Guid>> HandleAsync(CreateWidgetCommand command, CancellationToken cancellationToken)
    {
        trace.Calls.Add("handler");
        return Task.FromResult(Result.Success(Guid.NewGuid()));
    }
}

public sealed class GetWidgetHandler : IQueryHandler<GetWidgetQuery, string>
{
    public Task<Result<string>> HandleAsync(GetWidgetQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success("widget"));
}

public sealed class CreateWidgetValidator : IValidator<CreateWidgetCommand>
{
    public Task<IReadOnlyList<ErrorDetail>> ValidateAsync(CreateWidgetCommand request, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ErrorDetail>>(
            string.IsNullOrWhiteSpace(request.Name) ? [ErrorDetail.Required(nameof(request.Name))] : []);
}

/// <summary>Registered after the built-ins, so it must run innermost (after validation, right before the handler).</summary>
public sealed class InnermostBehavior<TRequest, TResult>(CallTrace trace) : IPipelineBehavior<TRequest, TResult>
    where TResult : Result, IFailureFactory<TResult>
{
    public Task<TResult> HandleAsync(TRequest request, Func<Task<TResult>> next, CancellationToken cancellationToken)
    {
        trace.Calls.Add("innermost-behavior");
        return next();
    }
}

public class PipelineTests
{
    private static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<CallTrace>();
        services.AddApplication();
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(InnermostBehavior<,>));
        services.AddCqrsFromAssembly(typeof(PipelineTests).Assembly);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Valid_command_runs_behaviors_then_handler()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateWidgetCommand, Guid>>();

        var result = await handler.HandleAsync(new CreateWidgetCommand("ok"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { "innermost-behavior", "handler" }, provider.GetRequiredService<CallTrace>().Calls);
    }

    [Fact]
    public async Task Invalid_command_short_circuits_before_inner_behaviors_and_handler()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<CreateWidgetCommand, Guid>>();

        var result = await handler.HandleAsync(new CreateWidgetCommand(" "), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(ErrorCodes.General.Validation, result.Error.Code);
        var detail = Assert.Single(result.Error.Details!);
        Assert.Equal("Name", detail.Field);
        Assert.Empty(provider.GetRequiredService<CallTrace>().Calls);
    }

    [Fact]
    public async Task Queries_go_through_the_pipeline_too()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<IQueryHandler<GetWidgetQuery, string>>();

        var result = await handler.HandleAsync(new GetWidgetQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal("widget", result.Value);
        Assert.Equal(new[] { "innermost-behavior" }, provider.GetRequiredService<CallTrace>().Calls);
    }
}

public class ValidationBehaviorTests
{
    [Fact]
    public async Task Without_validators_calls_next()
    {
        var behavior = new ValidationBehavior<CreateWidgetCommand, Result<Guid>>([]);
        var called = false;

        var result = await behavior.HandleAsync(new CreateWidgetCommand(""), () =>
        {
            called = true;
            return Task.FromResult(Result.Success(Guid.Empty));
        }, CancellationToken.None);

        Assert.True(called);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Aggregates_failures_from_all_validators()
    {
        var behavior = new ValidationBehavior<CreateWidgetCommand, Result>(
            [new CreateWidgetValidator(), new CreateWidgetValidator()]);

        var result = await behavior.HandleAsync(new CreateWidgetCommand(""), () => Task.FromResult(Result.Success()), CancellationToken.None);

        Assert.Equal(2, result.Error.Details!.Count);
    }
}
