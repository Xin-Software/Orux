using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations : IToolOperationsProjection,
    IToolOperations,
    ICommandRequests,
    ICommandCredentials,
    IBrainGuidance
{
    private readonly ICommitActions commits;
    private readonly IBrainReader brainData;
    private readonly IExecutionChanges executionChanges;
    private readonly ICommandBus commands;
    private readonly IDispatchStore dispatchData;
    private readonly IExecutionStore executionData;
    private readonly IGrantStore grantData;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Func<IBrainGuidance> getGuidance;
    private readonly BudgetPolicy Budget;
    private readonly Func<WorkflowCalls> getCalls;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly ExecutionLimits Limits;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly LedgerSessions Sessions;
    private readonly ISessionStateStore checkouts;
    private readonly Func<PromiseLedger> getCommitments;
    private readonly Func<DelegatedTasks> getDelegatedTasks;

    internal LedgerToolOperations(
        ICommitActions commits,
        IBrainReader brainData,
        IExecutionChanges executionChanges,
        ICommandBus commands,
        IDispatchStore dispatchData,
        IExecutionStore executionData,
        IGrantStore grantData,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        Func<BrainProfiles> getProfiles,
        Func<IBrainGuidance> getGuidance,
        BudgetPolicy Budget,
        Func<WorkflowCalls> getCalls,
        Catalog Catalog,
        DocumentLibrary Documents,
        ExecutionLimits Limits,
        Func<LedgerRunLifecycle> getRuns,
        LedgerSessions Sessions,
        ISessionStateStore checkouts,
        Func<PromiseLedger> getCommitments,
        Func<DelegatedTasks> getDelegatedTasks)
    {
        this.commits = commits;
        this.brainData = brainData;
        this.executionChanges = executionChanges;
        this.commands = commands;
        this.dispatchData = dispatchData;
        this.executionData = executionData;
        this.grantData = grantData;
        this.queries = queries;
        this.synchronization = synchronization;
        this.getProfiles = getProfiles;
        this.getGuidance = getGuidance;
        this.Budget = Budget;
        this.getCalls = getCalls;
        this.Catalog = Catalog;
        this.Documents = Documents;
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
    internal LedgerRunLifecycle Runs => getRuns();
    private PromiseLedger PromiseLedger => getCommitments();
    private DelegatedTasks DelegatedTasks => getDelegatedTasks();
}
