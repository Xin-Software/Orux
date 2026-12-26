using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerRunLifecycle(
    LedgerSession writer,
    ActiveRunRegistry Active,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCycle> getDiscovery,
    EventIngressStore Events,
    ExecutionLimits Limits,
    LedgerExecutionRecords Records,
    LedgerSessions Sessions,
    LedgerToolOperations Tools,
    Func<ExecutionLifecycle> getExecutionLifecycle) :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private DiscoveryCycle Discovery => getDiscovery();
    private ExecutionLifecycle ExecutionLifecycle => getExecutionLifecycle();
}
