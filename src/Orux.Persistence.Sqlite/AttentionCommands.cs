using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class AttentionCommands(
    SqliteWriteContext writer,
    Func<DecisionJournal> getJournal,
    Catalog Catalog,
    SqliteConversation Conversation,
    Func<DiscoveryCommands> getDiscovery,
    Func<LearningChanges> getChanges,
    Func<ProcedureCommands> getProcedures,
    ExecutionLimits Limits,
    MemoryQueries Memory)
{
    private DecisionJournal Journal => getJournal();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningChanges Changes => getChanges();
    private ProcedureCommands Procedures => getProcedures();
}
