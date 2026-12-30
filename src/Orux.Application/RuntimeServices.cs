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
        foreach (ServiceDescriptor descriptor in Capabilities)
            Forward(descriptor.ServiceType);

        void Forward(Type type) =>
            services.TryAddSingleton(type, sp =>
                sp.GetRequiredService<ApplicationRuntime>().messages.GetRequiredService(type));
    }

    private static IReadOnlyList<ServiceDescriptor> Capabilities { get; } = BuildCapabilities();

    private static IReadOnlyList<ServiceDescriptor> BuildCapabilities()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRunSessionPolicy, RunSessionPolicy>();
        Share<IRunSetup, RunSetup>();
        Share<IObjectiveQueue, BudgetPolicy>();
        Share<IWorkflowInvocations, WorkflowCalls>();
        Share<IRunAdmission, RunAdmission>();
        Share<ISessionQueries, SessionOperations>();
        Share<ISessionStore, SessionOperations>();
        Share<IResourceAccounting, ResourceAccounting>();
        Share<IExecutionRecords, ExecutionRecords>();
        Share<IManagedPublications, ManagedPublications>();
        Share<IWorkflowDefinitions, WorkflowDefinitions>();
        Share<IRunDispatch, RunDispatch>();
        Share<IBlockState, BlockState>();
        Share<ICheckpoints, BlockState>();
        Share<IResourceUse, ToolOperations>();
        Share<IToolOperations, ToolOperations>();
        Share<IBrainGuidance, BrainGuidance>();
        Share<ICommandCredentials, CommandCredentials>();
        Share<ICommandRequests, ShellRequests>();
        Share<IDiscoveryDispatch, DiscoveryDispatch>();

        return services.ToArray();

        void Share<T, TService>() where T : class where TService : class, T =>
            services.AddSingleton<T>(sp => sp.GetRequiredService<TService>());
    }
}
