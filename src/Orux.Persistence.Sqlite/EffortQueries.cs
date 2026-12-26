using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortQueries(
    SqliteWriteContext writer,
    Func<BrainProfiles> getProfiles,
    Func<ActivationQueries> getActivation,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCommands> getDiscovery,
    DocumentQueries Documents,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    Func<MemoryQueries> getMemory,
    SqliteAccounting accounting)
{
    private BrainProfiles Profiles => getProfiles();
    private ActivationQueries Activation => getActivation();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningCommands Learning => getLearning();
    private MemoryQueries Memory => getMemory();
}
