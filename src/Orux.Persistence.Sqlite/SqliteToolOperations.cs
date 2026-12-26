using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations(
    SqliteWriteContext writer,
    Func<BrainProfiles> getProfiles,
    Func<IBrainGuidance> getGuidance,
    BudgetPolicy Budget,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    DocumentLibrary Documents,
    Func<ReflectionEvidence> getEvidenceQueries,
    ExecutionLimits Limits,
    Func<SqliteRunLifecycle> getRuns,
    SqliteSessions Sessions,
    SessionCheckouts checkouts,
    Func<PromiseLedger> getCommitments,
    Func<DelegatedTasks> getDelegatedTasks) :
    IToolOperations,
    ICommandRequests,
    ICommandCredentials,
    IBrainGuidance
{
    internal BrainProfiles Profiles => getProfiles();
    private IBrainGuidance Guidance => getGuidance();
    internal WorkflowCalls Calls => getCalls();
    internal ReflectionEvidence ReflectionEvidence => getEvidenceQueries();
    internal SqliteRunLifecycle Runs => getRuns();
    private PromiseLedger PromiseLedger => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
