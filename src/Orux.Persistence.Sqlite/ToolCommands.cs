using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<BrainOperations> getBrain,
    BudgetQueries Budget,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    DocumentQueries Documents,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    Func<RunCommands> getRuns,
    SessionCommands Sessions,
    bool captureEvidence,
    SessionCheckouts checkouts,
    Func<Commitments> getCommitments,
    Func<DelegatedTasks> getDelegatedTasks) :
    IToolOperations,
    ICommandRequests,
    ICommandCredentials,
    IBrainGuidance
{
    private BrainOperations Brain => getBrain();
    private WorkflowCalls Calls => getCalls();
    private LearningCommands Learning => getLearning();
    private RunCommands Runs => getRuns();
    private Commitments Commitments => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
