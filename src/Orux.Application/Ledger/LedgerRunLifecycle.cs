using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerRunLifecycle :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly Catalog Catalog;
    private readonly EventIngressStore Events;
    private readonly LedgerExecutionRecords Records;
    private readonly LedgerSessions Sessions;
    private readonly LedgerToolOperations Tools;
    private readonly RunStatus runStatus;
    private readonly DiscoveryQueue discoveryQueue;
    private readonly RunSignals runSignals;
    private readonly InvocationHistory invocationHistory;

    internal LedgerRunLifecycle(
        ICommandBus commands,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        Catalog Catalog,
        EventIngressStore Events,
        LedgerExecutionRecords Records,
        LedgerSessions Sessions,
        LedgerToolOperations Tools,
        RunStatus runStatus,
        DiscoveryQueue discoveryQueue,
        RunSignals runSignals,
        InvocationHistory invocationHistory)
    {
        this.commands = commands;
        this.queries = queries;
        this.synchronization = synchronization;
        this.Catalog = Catalog;
        this.Events = Events;
        this.Records = Records;
        this.Sessions = Sessions;
        this.Tools = Tools;
        this.runStatus = runStatus;
        this.discoveryQueue = discoveryQueue;
        this.runSignals = runSignals;
        this.invocationHistory = invocationHistory;
    }
}
