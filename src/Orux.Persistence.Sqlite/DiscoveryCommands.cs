using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCommands(
    SqliteWriteContext writer,
    Func<Commitments> getCommitments,
    AttentionCommands Attention,
    Func<BrainConfiguration> getConfiguration,
    Func<ResourceQueries> getResources,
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
    private BrainConfiguration Configuration => getConfiguration();
    private ResourceQueries Resources => getResources();
    private LearningCommands Learning => getLearning();
}
