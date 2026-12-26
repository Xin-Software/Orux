using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class LearningCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    AttentionCommands Attention,
    Func<BrainOperations> getBrain,
    WorkflowCalls Calls,
    Catalog Catalog,
    IWorkflowDefinitions Definitions,
    DiscoveryCommands Discovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    MemoryQueries Memory,
    ExecutionQueries Records,
    RunCommands Runs,
    bool captureEvidence,
    Func<SqliteDatabase.RunServices> getServices)
{
    private BrainOperations Brain => getBrain();
    private SqliteDatabase.RunServices services => getServices();
}
