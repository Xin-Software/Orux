using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCommands(
    SqliteWriteContext writer,
    Func<Commitments> getCommitments,
    AttentionCommands Attention,
    Func<BrainOperations> getBrain,
    BudgetQueries Budget,
    Catalog Catalog,
    SqliteConversation Conversation,
    DocumentQueries Documents,
    EffortQueries Effort,
    Func<LearningCommands> getLearning,
    MemoryQueries Memory,
    RunCommands Runs,
    SessionCommands Sessions,
    SqliteAccounting accounting)
{
    private Commitments Commitments => getCommitments();
    private BrainOperations Brain => getBrain();
    private LearningCommands Learning => getLearning();
}
