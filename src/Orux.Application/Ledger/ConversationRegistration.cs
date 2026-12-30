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
            sp.GetRequiredService<IConversationStore>(),
            sp.GetRequiredService<ConversationReader>()));
        services.AddSingleton(sp => new ConversationAttention(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ITransactionPreview>(),
            sp.GetRequiredService<IUsageStore>(),
            sp.GetRequiredService<DecisionJournal>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<MemoryRecallIndex>(),
            sp.GetRequiredService<DiscoveryQueue>(),
            sp.GetRequiredService<ConversationAttentionReader>(),
            sp.GetRequiredService<ProcedureAuthorityReader>(),
            sp.GetRequiredService<ConversationReader>()));
        services.AddSingleton(sp => new BeliefRevision(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IConversationReader>(),
            sp.GetRequiredService<Catalog>()));
    }
}
