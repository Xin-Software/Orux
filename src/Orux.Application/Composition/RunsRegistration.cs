using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class RunsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<DiscoveryDispatch>();
        services.Share<IDiscoveryDispatch, DiscoveryDispatch>();
        services.AddSingleton<BlockMutations>();
        services.AddSingleton<OccurrenceRecords>();
        services.AddSingleton<RunExpiry>();
        services.AddSingleton<RunSignals>();
        services.Share<IRunWake, RunSignals>();
        services.AddSingleton<ExecutionLifecycle>();
        services.AddSingleton<ExecutionRecovery>();
        services.AddSingleton<IRunSessionPolicy, RunSessionPolicy>();
        services.AddSingleton<RunSetup>();
        services.Share<IRunSetup, RunSetup>();
        services.AddSingleton<AdmissionReceipts>();
        services.AddSingleton(sp => new EventIngressStore(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>()));
        services.AddSingleton<ExecutionRecords>();
        services.Share<IExecutionRecords, ExecutionRecords>();
    }
}
