using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class RunCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    ActiveRunRegistry Active,
    BlockCommands Blocks,
    Func<BrainOperations> getBrain,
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
    Func<SqliteDatabase.RunServices> getServices) :
    IRunAdmission,
    IRunDispatch,
    IDiscoveryDispatch,
    IHumanInteractions
{
    private BrainOperations Brain => getBrain();
    private DiscoveryCommands Discovery => getDiscovery();
    private EffortQueries Effort => getEffort();
    private SqliteDatabase.RunServices services => getServices();
}
