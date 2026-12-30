using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class ToolsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new LedgerToolOperations(
            sp.GetRequiredService<ICommitActions>(),
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<IExecutionChanges>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDispatchStore>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IGrantStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<Func<BrainProfiles>>(),
            sp.GetRequiredService<Func<IBrainGuidance>>(),
            sp.GetRequiredService<BudgetPolicy>(),
            sp.GetRequiredService<Func<WorkflowCalls>>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<Func<LedgerRunLifecycle>>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<ISessionStateStore>(),
            sp.GetRequiredService<Func<PromiseLedger>>(),
            sp.GetRequiredService<Func<DelegatedTasks>>()));
    }
}
