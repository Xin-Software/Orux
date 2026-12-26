using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class AttentionCommands(
    SqliteWriteContext writer,
    Func<DecisionJournal> getJournal,
    Catalog Catalog,
    SqliteConversation Conversation,
    Func<DiscoveryCommands> getDiscovery,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    MemoryQueries Memory)
{
    private DecisionJournal Journal => getJournal();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningCommands Learning => getLearning();
}
