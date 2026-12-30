using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class DiscoveryRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new DiscoveryCycle(
            sp.GetRequiredService<IBrainStore>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<IDiscoveryStore>(),
            sp.GetRequiredService<IDispatchReader>(),
            sp.GetRequiredService<IDocumentReader>(),
            sp.GetRequiredService<IExecutionReader>(),
            sp.GetRequiredService<IPromiseReader>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IRelationshipStore>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<PromiseLedger>(),
            sp.GetRequiredService<ConversationAttention>(),
            sp.GetRequiredService<BrainConfiguration>(),
            sp.GetRequiredService<BudgetPolicy>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<LedgerConversation>(),
            sp.GetRequiredService<DocumentLibrary>(),
            sp.GetRequiredService<EffortHistory>(),
            sp.GetRequiredService<Func<ExperimentReviews>>(),
            sp.GetRequiredService<Func<PersonalLearning>>(),
            sp.GetRequiredService<MemoryRecallIndex>(),
            sp.GetRequiredService<LedgerRunLifecycle>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<LedgerAccounting>()));
    }
}
