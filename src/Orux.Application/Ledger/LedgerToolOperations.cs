using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations(
    LedgerSession writer,
    Func<BrainProfiles> getProfiles,
    Func<IBrainGuidance> getGuidance,
    BudgetPolicy Budget,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    DocumentLibrary Documents,
    Func<ReflectionEvidence> getEvidenceQueries,
    ExecutionLimits Limits,
    Func<LedgerRunLifecycle> getRuns,
    LedgerSessions Sessions,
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
    internal LedgerRunLifecycle Runs => getRuns();
    private PromiseLedger PromiseLedger => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
