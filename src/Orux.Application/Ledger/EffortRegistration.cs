using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class EffortRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new EffortHistory(
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<IDispatchReader>(),
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<ITaskStore>(),
            sp.GetRequiredService<IUsageReader>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<LedgerAccounting>(),
            sp.GetRequiredService<WorkflowPolicy>(),
            sp.GetRequiredService<LearningReads>()));
        services.AddSingleton(sp => new BudgetPolicy(
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<IExecutionChanges>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IUsageStore>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<LedgerAccounting>()));
    }
}
