using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention(
    SqliteWriteContext writer,
    Func<DecisionJournal> getJournal,
    Catalog Catalog,
    SqliteConversation Conversation,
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
