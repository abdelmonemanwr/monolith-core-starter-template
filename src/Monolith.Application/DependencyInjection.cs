using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Monolith.Application.Abstractions.Messaging;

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
    /// Registers every command/query handler in this assembly against the interface it implements, so adding a
    /// feature never requires touching the composition root. Scoped lifetime: handlers commonly depend on a
    /// per-request DbContext.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        RegisterHandlers(services, typeof(DependencyInjection).Assembly);
        return services;
    }

    private static void RegisterHandlers(IServiceCollection services, Assembly assembly)
    {
        var concreteTypes = assembly.GetTypes().Where(t => t is { IsAbstract: false, IsInterface: false });

        foreach (var type in concreteTypes)
        {
            var handlerServices = type.GetInterfaces()
                .Where(i => i.IsGenericType && HandlerInterfaces.Contains(i.GetGenericTypeDefinition()));

            foreach (var service in handlerServices)
                services.AddScoped(service, type);
        }
    }
}
