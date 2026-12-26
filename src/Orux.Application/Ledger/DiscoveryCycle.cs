using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class DiscoveryCycle(
    LedgerSession writer,
    Func<PromiseLedger> getCommitments,
    ConversationAttention Attention,
    Func<BrainConfiguration> getConfiguration,
    Func<ResourceAccounting> getResources,
    BudgetPolicy Budget,
    Catalog Catalog,
    LedgerConversation Conversation,
    DocumentLibrary Documents,
    EffortHistory Effort,
    Func<ReflectionEvidence> getEvidenceQueries,
    Func<ExperimentReviews> getExperiments,
    Func<PersonalLearning> getPersonal,
    MemoryRecallIndex Memory,
    LedgerRunLifecycle Runs,
    LedgerSessions Sessions,
    LedgerAccounting accounting)
{
    private PromiseLedger PromiseLedger => getCommitments();
    internal BrainConfiguration Configuration => getConfiguration();
    private ResourceAccounting Resources => getResources();
    private ReflectionEvidence ReflectionEvidence => getEvidenceQueries();
    internal ExperimentReviews Experiments => getExperiments();
    internal PersonalLearning Personal => getPersonal();
}
