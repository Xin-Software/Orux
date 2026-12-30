using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class RunsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ExecutionEvidence>();
        services.AddSingleton<RunExpiry>();
        services.AddSingleton<RunSignals>();
        services.AddSingleton<RunStatus>();
        services.AddSingleton<ExecutionLifecycle>();
        services.AddSingleton<ExecutionRecovery>();
        services.AddSingleton<RunSetup>();
        services.AddSingleton(sp => new LedgerRunLifecycle(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<EventIngressStore>(),
            sp.GetRequiredService<LedgerExecutionRecords>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<LedgerToolOperations>(),
            sp.GetRequiredService<RunStatus>(),
            sp.GetRequiredService<DiscoveryQueue>(),
            sp.GetRequiredService<RunSignals>(),
            sp.GetRequiredService<InvocationHistory>()));
        services.AddSingleton(sp => new EventIngressStore(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>()));
        services.AddSingleton(sp => new LedgerExecutionRecords(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<IResourceAccounting>(),
            sp.GetRequiredService<ExecutionEvidence>(),
            sp.GetRequiredService<InvocationHistory>(),
            sp.GetRequiredService<WorkflowPolicy>()));
    }
}
