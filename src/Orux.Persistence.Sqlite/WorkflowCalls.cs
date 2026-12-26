using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<AttentionCommands> getAttention,
    BlockCommands Blocks,
    Func<BrainProfiles> getProfiles,
    BudgetQueries Budget,
    Catalog Catalog,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    Func<RunCommands> getRuns,
    SessionCommands Sessions,
    ToolCommands Tools,
    SqliteAccounting accounting,
    SessionCheckouts checkouts) :
    IWorkflowInvocations
{
    private AttentionCommands Attention => getAttention();
    private BrainProfiles Profiles => getProfiles();
    private LearningCommands Learning => getLearning();
    private RunCommands Runs => getRuns();
}
