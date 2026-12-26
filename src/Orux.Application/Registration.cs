using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

internal static class Registration
{
    internal static void AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<ICommandBus, CommandBus>();
        services.AddSingleton<IQueryBus, QueryBus>();
        services.AddScoped<EventSink>();
        services.AddScoped<IEventSink>(sp => sp.GetRequiredService<EventSink>());
        services.AddScoped(typeof(ICommandMiddleware<,>), typeof(UnitOfWorkMiddleware<,>));
        services.AddScoped(typeof(ICommandMiddleware<,>), typeof(DispatchEventsMiddleware<,>));
        foreach (Type type in typeof(Registration).Assembly.GetTypes())
            if (type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters)
                Register(services, type);
    }

    private static void Register(IServiceCollection services, Type type)
    {
        foreach (Type contract in type.GetInterfaces().Where(i => i.IsGenericType))
        {
            Type definition = contract.GetGenericTypeDefinition();
            if (definition == typeof(IEventHandler<>))
                services.AddKeyedScoped(
                    typeof(IEventHandler),
                    contract.GenericTypeArguments[0],
                    type);
            else if (definition == typeof(ICommandHandler<,>)
                || definition == typeof(IQueryHandler<,>))
                services.AddScoped(contract, type);
        }
    }
}
