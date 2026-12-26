using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortQueries(
    SqliteWriteContext writer,
    Func<BrainOperations> getBrain,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    DocumentQueries Documents,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    Func<MemoryQueries> getMemory,
    SqliteAccounting accounting)
{
    private BrainOperations Brain => getBrain();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningCommands Learning => getLearning();
    private MemoryQueries Memory => getMemory();
}
