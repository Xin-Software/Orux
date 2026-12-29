using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls(
    LedgerSession writer,
    GrantAuthority Access,
    Func<ConversationAttention> getAttention,
    LedgerBlockState Blocks,
    Func<BrainProfiles> getProfiles,
    BudgetPolicy Budget,
    Catalog Catalog,
    Func<ProcedureAuthority> getProcedures,
    ExecutionLimits Limits,
    Func<LedgerRunLifecycle> getRuns,
    LedgerSessions Sessions,
    LedgerToolOperations Tools,
    LedgerAccounting accounting,
    ISessionStateStore checkouts) : IWorkflowCallsProjection,
    IWorkflowInvocations
{
    private ConversationAttention Attention => getAttention();
    private BrainProfiles Profiles => getProfiles();
    private ProcedureAuthority Procedures => getProcedures();
    internal LedgerRunLifecycle Runs => getRuns();
}
