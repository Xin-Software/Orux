using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerRunLifecycle :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private readonly ICommitActions commits;
    private readonly ICommandBus commands;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly ActiveRunRegistry Active;
    private readonly WorkflowCalls Calls;
    private readonly Catalog Catalog;
    private readonly Func<DiscoveryCycle> getDiscovery;
    private readonly EventIngressStore Events;
    private readonly ExecutionLimits Limits;
    private readonly LedgerExecutionRecords Records;
    private readonly LedgerSessions Sessions;
    private readonly LedgerToolOperations Tools;
    private readonly Func<ExecutionLifecycle> getExecutionLifecycle;

    internal LedgerRunLifecycle(
        ICommitActions commits,
        ICommandBus commands,
        IExecutionStore executionData,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        ActiveRunRegistry Active,
        WorkflowCalls Calls,
        Catalog Catalog,
        Func<DiscoveryCycle> getDiscovery,
        EventIngressStore Events,
        ExecutionLimits Limits,
        LedgerExecutionRecords Records,
        LedgerSessions Sessions,
        LedgerToolOperations Tools,
        Func<ExecutionLifecycle> getExecutionLifecycle)
    {
        this.commits = commits;
        this.commands = commands;
        this.executionData = executionData;
        this.queries = queries;
        this.synchronization = synchronization;
        this.Active = Active;
        this.Calls = Calls;
        this.Catalog = Catalog;
        this.getDiscovery = getDiscovery;
        this.Events = Events;
        this.Limits = Limits;
        this.Records = Records;
        this.Sessions = Sessions;
        this.Tools = Tools;
        this.getExecutionLifecycle = getExecutionLifecycle;
    }

    private DiscoveryCycle Discovery => getDiscovery();
    private ExecutionLifecycle ExecutionLifecycle => getExecutionLifecycle();
}
