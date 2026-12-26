using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls(
    SqliteWriteContext writer,
    GrantAuthority Access,
    Func<ConversationAttention> getAttention,
    SqliteBlockState Blocks,
    Func<BrainProfiles> getProfiles,
    BudgetPolicy Budget,
    Catalog Catalog,
    Func<ProcedureAuthority> getProcedures,
    ExecutionLimits Limits,
    Func<SqliteRunLifecycle> getRuns,
    SqliteSessions Sessions,
    SqliteToolOperations Tools,
    SqliteAccounting accounting,
    SessionCheckouts checkouts) :
    IWorkflowInvocations
{
    private ConversationAttention Attention => getAttention();
    private BrainProfiles Profiles => getProfiles();
    private ProcedureAuthority Procedures => getProcedures();
    internal SqliteRunLifecycle Runs => getRuns();
}
