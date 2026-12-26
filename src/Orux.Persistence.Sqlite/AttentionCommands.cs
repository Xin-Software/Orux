using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class AttentionCommands(
    SqliteWriteContext writer,
    Func<BrainOperations> getBrain,
    Catalog Catalog,
    SqliteConversation Conversation,
    Func<DiscoveryCommands> getDiscovery,
    Func<LearningCommands> getLearning,
    ExecutionLimits Limits,
    MemoryQueries Memory)
{
    private BrainOperations Brain => getBrain();
    private DiscoveryCommands Discovery => getDiscovery();
    private LearningCommands Learning => getLearning();
}
