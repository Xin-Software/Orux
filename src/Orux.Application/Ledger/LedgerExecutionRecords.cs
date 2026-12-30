using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords :
    IExecutionRecords
{
    private readonly ICommandBus commands;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly IResourceAccounting accounting;
    private readonly ExecutionEvidence executionEvidence;
    private readonly InvocationHistory invocationHistory;
    private readonly WorkflowPolicy workflowPolicy;

    internal LedgerExecutionRecords(
        ICommandBus commands,
        IExecutionStore executionData,
        IQueryBus queries,
        Catalog Catalog,
        ExecutionLimits Limits,
        IResourceAccounting accounting,
        ExecutionEvidence executionEvidence,
        InvocationHistory invocationHistory,
        WorkflowPolicy workflowPolicy)
    {
        this.commands = commands;
        this.executionData = executionData;
        this.queries = queries;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.accounting = accounting;
        this.executionEvidence = executionEvidence;
        this.invocationHistory = invocationHistory;
        this.workflowPolicy = workflowPolicy;
    }
}
