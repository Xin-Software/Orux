using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class EffortHistory : IEffortHistoryProjection
{
    private readonly IBrainReader brainData;
    private readonly ICommandBus commands;
    private readonly IConversationReader conversationData;
    private readonly IDispatchReader dispatchData;
    private readonly IDocumentReader documentData;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly ITaskStore taskData;
    private readonly IUsageReader usageData;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly ExecutionLimits Limits;
    private readonly LedgerAccounting accounting;
    private readonly WorkflowPolicy workflowPolicy;
    private readonly LearningReads learningReads;

    internal EffortHistory(
        IBrainReader brainData,
        ICommandBus commands,
        IConversationReader conversationData,
        IDispatchReader dispatchData,
        IDocumentReader documentData,
        IExecutionStore executionData,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        ITaskStore taskData,
        IUsageReader usageData,
        Catalog Catalog,
        DocumentLibrary Documents,
        ExecutionLimits Limits,
        LedgerAccounting accounting,
        WorkflowPolicy workflowPolicy,
        LearningReads learningReads)
    {
        this.brainData = brainData;
        this.commands = commands;
        this.conversationData = conversationData;
        this.dispatchData = dispatchData;
        this.documentData = documentData;
        this.executionData = executionData;
        this.queries = queries;
        this.synchronization = synchronization;
        this.taskData = taskData;
        this.usageData = usageData;
        this.Catalog = Catalog;
        this.Documents = Documents;
        this.Limits = Limits;
        this.accounting = accounting;
        this.workflowPolicy = workflowPolicy;
        this.learningReads = learningReads;
    }
}
