using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class MemoryQueries(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<BrainOperations> getBrain,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    Func<LearningCommands> getLearning)
{
    private BrainOperations Brain => getBrain();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningCommands Learning => getLearning();
}
