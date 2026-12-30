using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class RunsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ExecutionLifecycle>();
        services.AddSingleton<ExecutionRecovery>();
        services.AddSingleton<RunSetup>();
        services.AddSingleton<WorkflowCalls>();
        services.AddSingleton(sp => new LedgerRunLifecycle(
            sp.GetRequiredService<ICommitActions>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<ActiveRunRegistry>(),
            sp.GetRequiredService<WorkflowCalls>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<Func<DiscoveryCycle>>(),
            sp.GetRequiredService<EventIngressStore>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<LedgerExecutionRecords>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<LedgerToolOperations>(),
            sp.GetRequiredService<Func<ExecutionLifecycle>>()));
        services.AddSingleton(sp => new EventIngressStore(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>()));
        services.AddSingleton(sp => new LedgerExecutionRecords(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<LedgerBlockState>(),
            sp.GetRequiredService<WorkflowCalls>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<IResourceAccounting>()));
    }
}
