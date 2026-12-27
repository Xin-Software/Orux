using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations :
    IToolOperations,
    ICommandRequests,
    ICommandCredentials,
    IBrainGuidance
{
    private readonly LedgerSession writer;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Func<IBrainGuidance> getGuidance;
    private readonly BudgetPolicy Budget;
    private readonly Func<WorkflowCalls> getCalls;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly Func<ReflectionEvidence> getEvidenceQueries;
    private readonly ExecutionLimits Limits;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly LedgerSessions Sessions;
    private readonly ISessionStateStore checkouts;
    private readonly Func<PromiseLedger> getCommitments;
    private readonly Func<DelegatedTasks> getDelegatedTasks;

    internal LedgerToolOperations(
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
        ISessionStateStore checkouts,
        Func<PromiseLedger> getCommitments,
        Func<DelegatedTasks> getDelegatedTasks)
    {
        this.writer = writer;
        this.getProfiles = getProfiles;
        this.getGuidance = getGuidance;
        this.Budget = Budget;
        this.getCalls = getCalls;
        this.Catalog = Catalog;
        this.Documents = Documents;
        this.getEvidenceQueries = getEvidenceQueries;
        this.Limits = Limits;
        this.getRuns = getRuns;
        this.Sessions = Sessions;
        this.checkouts = checkouts;
        this.getCommitments = getCommitments;
        this.getDelegatedTasks = getDelegatedTasks;
    }

    internal BrainProfiles Profiles => getProfiles();
    private IBrainGuidance Guidance => getGuidance();
    internal WorkflowCalls Calls => getCalls();
    internal ReflectionEvidence ReflectionEvidence => getEvidenceQueries();
    internal LedgerRunLifecycle Runs => getRuns();
    private PromiseLedger PromiseLedger => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
