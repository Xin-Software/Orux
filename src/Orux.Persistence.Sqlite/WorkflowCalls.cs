using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<AttentionCommands> getAttention,
    BlockCommands Blocks,
    Func<BrainOperations> getBrain,
    BudgetQueries Budget,
    Catalog Catalog,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    Func<RunCommands> getRuns,
    SessionCommands Sessions,
    ToolCommands Tools,
    SqliteAccounting accounting,
    SessionCheckouts checkouts,
    Func<SqliteDatabase.RunServices> getServices) :
    IWorkflowInvocations
{
    private AttentionCommands Attention => getAttention();
    private BrainOperations Brain => getBrain();
    private LearningCommands Learning => getLearning();
    private RunCommands Runs => getRuns();
    private SqliteDatabase.RunServices services => getServices();
}
