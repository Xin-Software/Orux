using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class RunsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<RunAdmission>();
        services.AddSingleton<DiscoveryDispatch>();
        services.AddSingleton<BlockMutations>();
        services.AddSingleton<OccurrenceRecords>();
        services.AddSingleton<RunExpiry>();
        services.AddSingleton<RunSignals>();
        services.AddSingleton<ExecutionLifecycle>();
        services.AddSingleton<ExecutionRecovery>();
        services.AddSingleton<RunSetup>();
        services.AddSingleton<RunDispatch>();
        services.AddSingleton(sp => new EventIngressStore(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>()));
        services.AddSingleton<ExecutionRecords>();
    }
}
