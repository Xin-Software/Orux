using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DiscoveryCycle(
    SqliteWriteContext writer,
    Func<PromiseLedger> getCommitments,
    ConversationAttention Attention,
    Func<BrainConfiguration> getConfiguration,
    Func<ResourceAccounting> getResources,
    BudgetPolicy Budget,
    Catalog Catalog,
    SqliteConversation Conversation,
    DocumentLibrary Documents,
    EffortHistory Effort,
    Func<ReflectionEvidence> getEvidenceQueries,
    Func<ExperimentReviews> getExperiments,
    Func<PersonalLearning> getPersonal,
    MemoryRecallIndex Memory,
    SqliteRunLifecycle Runs,
    SqliteSessions Sessions,
    SqliteAccounting accounting)
{
    private PromiseLedger PromiseLedger => getCommitments();
    internal BrainConfiguration Configuration => getConfiguration();
    private ResourceAccounting Resources => getResources();
    private ReflectionEvidence ReflectionEvidence => getEvidenceQueries();
    internal ExperimentReviews Experiments => getExperiments();
    internal PersonalLearning Personal => getPersonal();
}
