using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle
{
    private readonly LedgerSession writer;
    private readonly Func<PromiseLedger> getCommitments;
    private readonly ConversationAttention Attention;
    private readonly Func<BrainConfiguration> getConfiguration;
    private readonly Func<ResourceAccounting> getResources;
    private readonly BudgetPolicy Budget;
    private readonly Catalog Catalog;
    private readonly LedgerConversation Conversation;
    private readonly DocumentLibrary Documents;
    private readonly EffortHistory Effort;
    private readonly Func<ReflectionEvidence> getEvidenceQueries;
    private readonly Func<ExperimentReviews> getExperiments;
    private readonly Func<PersonalLearning> getPersonal;
    private readonly MemoryRecallIndex Memory;
    private readonly LedgerRunLifecycle Runs;
    private readonly LedgerSessions Sessions;
    private readonly LedgerAccounting accounting;

    internal DiscoveryCycle(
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
        this.writer = writer;
        this.getCommitments = getCommitments;
        this.Attention = Attention;
        this.getConfiguration = getConfiguration;
        this.getResources = getResources;
        this.Budget = Budget;
        this.Catalog = Catalog;
        this.Conversation = Conversation;
        this.Documents = Documents;
        this.Effort = Effort;
        this.getEvidenceQueries = getEvidenceQueries;
        this.getExperiments = getExperiments;
        this.getPersonal = getPersonal;
        this.Memory = Memory;
        this.Runs = Runs;
        this.Sessions = Sessions;
        this.accounting = accounting;
    }

    private PromiseLedger PromiseLedger => getCommitments();
    internal BrainConfiguration Configuration => getConfiguration();
    private ResourceAccounting Resources => getResources();
    private ReflectionEvidence ReflectionEvidence => getEvidenceQueries();
    internal ExperimentReviews Experiments => getExperiments();
    internal PersonalLearning Personal => getPersonal();
}
