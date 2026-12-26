using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class RunCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    ActiveRunRegistry Active,
    BlockCommands Blocks,
    Func<BrainProfiles> getProfiles,
    Func<BrainAdmission> getAdmissionQueue,
    BudgetQueries Budget,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    Func<EffortQueries> getEffort,
    EventCommands Events,
    ExecutionLimits Limits,
    ExecutionQueries Records,
    SessionCommands Sessions,
    ToolCommands Tools,
    SqliteAccounting accounting,
    SessionCheckouts checkouts,
    ExecutionRecovery ExecutionRecovery,
    Func<ExecutionLifecycle> getExecutionLifecycle) :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private BrainProfiles Profiles => getProfiles();
    private BrainAdmission AdmissionQueue => getAdmissionQueue();
    private DiscoveryCommands Discovery => getDiscovery();
    private EffortQueries Effort => getEffort();
    private ExecutionLifecycle ExecutionLifecycle => getExecutionLifecycle();
}
