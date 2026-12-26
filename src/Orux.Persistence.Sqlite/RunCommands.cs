using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class RunCommands(
    SqliteWriteContext writer,
    RunReader reader,
    ActiveRunRegistry Active,
    BlockCommands Blocks,
    BudgetQueries Budget,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    EventCommands Events,
    ExecutionLimits Limits,
    ExecutionQueries Records,
    SessionCommands Sessions,
    ToolCommands Tools,
    SqliteAccounting accounting,
    ExecutionRecovery ExecutionRecovery,
    Func<ExecutionLifecycle> getExecutionLifecycle) :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private DiscoveryCommands Discovery => getDiscovery();
    private ExecutionLifecycle ExecutionLifecycle => getExecutionLifecycle();
}
