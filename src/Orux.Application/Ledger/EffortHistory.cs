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
    private readonly WorkflowCalls Calls;
    private readonly Catalog Catalog;
    private readonly DocumentLibrary Documents;
    private readonly Func<PersonalLearning> getPersonal;
    private readonly ExecutionLimits Limits;
    private readonly LedgerAccounting accounting;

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
        WorkflowCalls Calls,
        Catalog Catalog,
        DocumentLibrary Documents,
        Func<PersonalLearning> getPersonal,
        ExecutionLimits Limits,
        LedgerAccounting accounting)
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
        this.Calls = Calls;
        this.Catalog = Catalog;
        this.Documents = Documents;
        this.getPersonal = getPersonal;
        this.Limits = Limits;
        this.accounting = accounting;
    }

    private PersonalLearning Personal => getPersonal();
}
