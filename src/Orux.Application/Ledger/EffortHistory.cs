using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory
{
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IDocumentReader documentData;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly ITaskStore taskData;
    private readonly IUsageReader usageData;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly ExecutionLimits Limits;
    private readonly LearningReads learningReads;
    private readonly EffortHistoryReader effortReader;

    internal EffortHistory(
        ICommandBus commands,
        IConversationReader conversationData,
        IDocumentReader documentData,
        IExecutionStore executionData,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        ITaskStore taskData,
        IUsageReader usageData,
        Catalog Catalog,
        DocumentLibrary Documents,
        ExecutionLimits Limits,
        LearningReads learningReads,
        EffortHistoryReader effortReader)
    {
        this.commands = commands;
        this.conversationData = conversationData;
        this.documentData = documentData;
        this.executionData = executionData;
        this.queries = queries;
        this.synchronization = synchronization;
        this.taskData = taskData;
        this.usageData = usageData;
        this.Catalog = Catalog;
        this.Documents = Documents;
        this.Limits = Limits;
        this.learningReads = learningReads;
        this.effortReader = effortReader;
    }
}
