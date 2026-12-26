using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class ConversationAttention(
    LedgerSession writer,
    Func<DecisionJournal> getJournal,
    Catalog Catalog,
    LedgerConversation Conversation,
    Func<DiscoveryCycle> getDiscovery,
    Func<LearningChanges> getChanges,
    Func<ProcedureAuthority> getProcedures,
    ExecutionLimits Limits,
    MemoryRecallIndex Memory)
{
    internal DecisionJournal Journal => getJournal();
    private DiscoveryCycle Discovery => getDiscovery();
    private LearningChanges Changes => getChanges();
    private ProcedureAuthority Procedures => getProcedures();
}
