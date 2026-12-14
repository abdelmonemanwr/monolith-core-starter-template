using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Monolith.Application.Abstractions.Messaging;
using Monolith.Application.Abstractions.Validation;
using Monolith.Application.Common.Behaviors;
using Monolith.Application.Features.Auth;
using Monolith.Application.Features.Media;

namespace Monolith.Application;

public static class DependencyInjection
{
    private static readonly Type[] HandlerInterfaces =
    [
        typeof(ICommandHandler<>),
        typeof(ICommandHandler<,>),
        typeof(IQueryHandler<,>)
    ];

    /// <summary>
    /// Pipeline order = registration order, first is outermost:
    /// telemetry (times everything) -> logging -> validation -> idempotency (opt-in via IIdempotentCommand) -> handler.
    /// </summary>
    private static readonly Type[] PipelineBehaviors =
    [
        typeof(TelemetryBehavior<,>),
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(IdempotencyBehavior<,>)
    ];

    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        foreach (var behavior in PipelineBehaviors)
            services.AddScoped(typeof(IPipelineBehavior<,>), behavior);

        // Scoped: depends on the (future) per-request user/token stores. The policy only reads options, so a singleton is enough.
        services.AddScoped<AuthSessionService>();
        services.AddSingleton<MediaUploadPolicy>();

        return services.AddCqrsFromAssembly(typeof(DependencyInjection).Assembly);
    }

    /// <summary>
    /// Registers every handler (wrapped in the behavior pipeline) and every <see cref="IValidator{TRequest}"/> found in
    /// <paramref name="assembly"/>, so adding a feature never touches the composition root. Scoped lifetime: handlers
    /// commonly depend on a per-request DbContext. Public so tests (or extra modules) can scan their own assembly.
    /// </summary>
    public static IServiceCollection AddCqrsFromAssembly(this IServiceCollection services, Assembly assembly)
    {
        var concreteTypes = assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false, IsGenericTypeDefinition: false });

        foreach (var type in concreteTypes)
        {
            foreach (var service in type.GetInterfaces().Where(i => i.IsGenericType))
            {
                var definition = service.GetGenericTypeDefinition();

                if (definition == typeof(IValidator<>))
                {
                    services.AddScoped(service, type);
                }
                else if (HandlerInterfaces.Contains(definition))
                {
                    // The raw handler is registered as itself; the interface resolves to the decorated pipeline.
                    services.TryAddScoped(type);
                    services.AddScoped(service, sp => CreatePipeline(sp, service, sp.GetRequiredService(type)));
                }
            }
        }

        return services;
    }

    private static object CreatePipeline(IServiceProvider provider, Type handlerInterface, object inner)
    {
        var definition = handlerInterface.GetGenericTypeDefinition();
        var pipelineDefinition =
            definition == typeof(ICommandHandler<>) ? typeof(CommandPipeline<>) :
            definition == typeof(ICommandHandler<,>) ? typeof(CommandPipeline<,>) :
            typeof(QueryPipeline<,>);

        var pipelineType = pipelineDefinition.MakeGenericType(handlerInterface.GetGenericArguments());
        return ActivatorUtilities.CreateInstance(provider, pipelineType, inner);
    }
}
