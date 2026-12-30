using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

public sealed partial class ApplicationRuntime
{
    private T Resolve<T>() where T : class => messages.GetRequiredService<T>();

    internal static void RegisterServices(IServiceCollection services)
    {
        foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
            Forward(descriptor.ServiceType);
        Forward(typeof(ICommandBus));
        Forward(typeof(IQueryBus));
        Forward(typeof(Catalog));
        Forward(typeof(ActiveRunRegistry));
        Forward(typeof(ExecutionLimits));
        Forward(typeof(TimeProvider));
        Forward(typeof(IStorageStatistics));

        void Forward(Type type) =>
            services.TryAddSingleton(type, sp =>
                sp.GetRequiredService<ApplicationRuntime>().messages.GetRequiredService(type));
    }
}
