using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<BrainProfiles> getProfiles,
    Func<IBrainGuidance> getGuidance,
    BudgetQueries Budget,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    DocumentQueries Documents,
    Func<EvidenceQueries> getEvidenceQueries,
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
    private BrainProfiles Profiles => getProfiles();
    private IBrainGuidance Guidance => getGuidance();
    private WorkflowCalls Calls => getCalls();
    private EvidenceQueries EvidenceQueries => getEvidenceQueries();
    private RunCommands Runs => getRuns();
    private Commitments Commitments => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
