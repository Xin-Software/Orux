using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls(
    ICommitActions commits,
    IBrainStore brainData,
    ICommandBus commands,
    IContextReader contextData,
    IExecutionStore executionData,
    IPromiseStore promiseData,
    IQueryBus queries,
    GrantAuthority Access,
    ConversationAttention Attention,
    LedgerBlockState Blocks,
    Func<BrainProfiles> getProfiles,
    BudgetPolicy Budget,
    Catalog Catalog,
    ProcedureAuthority Procedures,
    ExecutionLimits Limits,
    Func<LedgerRunLifecycle> getRuns,
    LedgerSessions Sessions,
    LedgerToolOperations Tools,
    IResourceAccounting accounting,
    ISessionStateStore checkouts) : IWorkflowCallsProjection,
    IWorkflowInvocations
{
    private BrainProfiles Profiles => getProfiles();
    internal LedgerRunLifecycle Runs => getRuns();
}
