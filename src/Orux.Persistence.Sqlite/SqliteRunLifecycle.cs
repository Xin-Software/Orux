using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteRunLifecycle(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCycle> getDiscovery,
    EventIngressStore Events,
    ExecutionLimits Limits,
    SqliteExecutionRecords Records,
    SqliteSessions Sessions,
    SqliteToolOperations Tools,
    Func<ExecutionLifecycle> getExecutionLifecycle) :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private DiscoveryCycle Discovery => getDiscovery();
    private ExecutionLifecycle ExecutionLifecycle => getExecutionLifecycle();
}
