using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class DiscoveryCycle : IDiscoveryCycleProjection
{
    private readonly IBrainStore brainData;
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IDiscoveryStore discoveryData;
    private readonly IDispatchReader dispatchData;
    private readonly IDocumentReader documentData;
    private readonly IExecutionReader executionData;
    private readonly IPromiseReader promiseData;
    private readonly IQueryBus queries;
    private readonly IRelationshipStore relationshipData;
    private readonly ILedgerSynchronization synchronization;
    private readonly PromiseLedger PromiseLedger;
    private readonly ConversationAttention Attention;
    private readonly BrainConfiguration Configuration;
    private readonly BudgetPolicy Budget;
    private readonly Catalog Catalog;
    private readonly LedgerConversation Conversation;
    private readonly DocumentLibrary Documents;
    private readonly EffortHistory Effort;
    private readonly Func<ExperimentReviews> getExperiments;
    private readonly Func<PersonalLearning> getPersonal;
    private readonly MemoryRecallIndex Memory;
    private readonly LedgerRunLifecycle Runs;
    private readonly LedgerSessions Sessions;
    private readonly LedgerAccounting accounting;

    internal DiscoveryCycle(
        IBrainStore brainData,
        ICommandBus commands,
        IConversationReader conversationData,
        IDiscoveryStore discoveryData,
        IDispatchReader dispatchData,
        IDocumentReader documentData,
        IExecutionReader executionData,
        IPromiseReader promiseData,
        IQueryBus queries,
        IRelationshipStore relationshipData,
        ILedgerSynchronization synchronization,
        PromiseLedger PromiseLedger,
        ConversationAttention Attention,
        BrainConfiguration Configuration,
        BudgetPolicy Budget,
        Catalog Catalog,
        LedgerConversation Conversation,
        DocumentLibrary Documents,
        EffortHistory Effort,
        Func<ExperimentReviews> getExperiments,
        Func<PersonalLearning> getPersonal,
        MemoryRecallIndex Memory,
        LedgerRunLifecycle Runs,
        LedgerSessions Sessions,
        LedgerAccounting accounting)
    {
        this.brainData = brainData;
        this.commands = commands;
        this.conversationData = conversationData;
        this.discoveryData = discoveryData;
        this.dispatchData = dispatchData;
        this.documentData = documentData;
        this.executionData = executionData;
        this.promiseData = promiseData;
        this.queries = queries;
        this.relationshipData = relationshipData;
        this.synchronization = synchronization;
        this.PromiseLedger = PromiseLedger;
        this.Attention = Attention;
        this.Configuration = Configuration;
        this.Budget = Budget;
        this.Catalog = Catalog;
        this.Conversation = Conversation;
        this.Documents = Documents;
        this.Effort = Effort;
        this.getExperiments = getExperiments;
        this.getPersonal = getPersonal;
        this.Memory = Memory;
        this.Runs = Runs;
        this.Sessions = Sessions;
        this.accounting = accounting;
    }

    internal ExperimentReviews Experiments => getExperiments();
    internal PersonalLearning Personal => getPersonal();
}
