using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class ConversationRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<DecisionRecovery>();
        services.AddSingleton<SubjectCapture>();
        services.AddSingleton(sp => new LedgerConversation(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationStore>(),
            sp.GetRequiredService<IDiscoveryReader>(),
            sp.GetRequiredService<Catalog>()));
        services.AddSingleton(sp => new ConversationAttention(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationStore>(),
            sp.GetRequiredService<IPromiseReader>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ITransactionPreview>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<IUsageStore>(),
            sp.GetRequiredService<DecisionJournal>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<LedgerConversation>(),
            sp.GetRequiredService<ProcedureAuthority>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<MemoryRecallIndex>(),
            sp.GetRequiredService<DiscoveryQueue>()));
        services.AddSingleton(sp => new BeliefRevision(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<IPromiseReader>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<Catalog>()));
    }
}
