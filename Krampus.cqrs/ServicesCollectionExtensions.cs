using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Reflection;

namespace Krampus.cqrs;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCqrs(
        this IServiceCollection services, params Assembly[] handlerAssemblies)
    {
        services.TryAddScoped<IDispatcher, Dispatcher>();

        foreach (var assembly in handlerAssemblies.Distinct())
            RegisterHandlers(services, assembly);

        return services;
    }

    private static void RegisterHandlers(IServiceCollection services, Assembly assembly)
    {
        var candidates = assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

        foreach (var type in candidates)
        {
            var handlerInterfaces = type.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));

            foreach (var handlerInterface in handlerInterfaces)
            {
                var existing = services.FirstOrDefault(d => d.ServiceType == handlerInterface);
                if (existing is not null)
                {
                    if (existing.ImplementationType == type) continue;

                    throw new InvalidOperationException(
                        $"'{handlerInterface.GenericTypeArguments[0].Name}' already has a handler: " +
                        $"{existing.ImplementationType?.Name}. Only one handler per request is allowed.");
                }

                services.AddScoped(handlerInterface, type);
            }
        }
    }
}