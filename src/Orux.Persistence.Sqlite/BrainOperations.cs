using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations(
    SqliteWriteContext writer,
    GrantCommands Access,
    AttentionCommands Attention,
    BudgetQueries Budget,
    WorkflowCalls Calls,
    Catalog Catalog,
    SqliteConversation Conversation,
    IWorkflowDefinitions Definitions,
    DiscoveryCommands Discovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    LearningCommands Learning,
    ExecutionLimits Limits,
    MemoryQueries Memory,
    ExecutionQueries Records,
    RunCommands Runs,
    SessionCommands Sessions,
    ToolCommands Tools,
    SqliteAccounting accounting,
    Func<SqliteDatabase.RunServices> getServices) :
    IBrainGuidance
{
    private SqliteDatabase.RunServices services => getServices();
}
