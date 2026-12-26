using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls(
    Func<SqliteRunStore> runStore,
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<AttentionCommands> getAttention,
    BlockCommands Blocks,
    Func<BrainProfiles> getProfiles,
    BudgetQueries Budget,
    Catalog Catalog,
    Func<ProcedureCommands> getProcedures,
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
    private ProcedureCommands Procedures => getProcedures();
    private RunCommands Runs => getRuns();
}
