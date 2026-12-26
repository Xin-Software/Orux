using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EffortHistory(
    SqliteWriteContext writer,
    Func<BrainProfiles> getProfiles,
    Func<ActivationContext> getActivation,
    WorkflowCalls Calls,
    Catalog Catalog,
    Func<DiscoveryCycle> getDiscovery,
    DocumentLibrary Documents,
    Func<PersonalLearning> getPersonal,
    ExecutionLimits Limits,
    Func<MemoryRecallIndex> getMemory,
    SqliteAccounting accounting)
{
    internal BrainProfiles Profiles => getProfiles();
    private ActivationContext Activation => getActivation();
    internal DiscoveryCycle Discovery => getDiscovery();
    private PersonalLearning Personal => getPersonal();
    internal MemoryRecallIndex Memory => getMemory();
}
