using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords :
    IExecutionRecords
{
    private readonly ICommandBus commands;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly LedgerBlockState Blocks;
    private readonly WorkflowCalls Calls;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly IResourceAccounting accounting;

    internal LedgerExecutionRecords(
        ICommandBus commands,
        IExecutionStore executionData,
        IQueryBus queries,
        LedgerBlockState Blocks,
        WorkflowCalls Calls,
        Catalog Catalog,
        ExecutionLimits Limits,
        IResourceAccounting accounting)
    {
        this.commands = commands;
        this.executionData = executionData;
        this.queries = queries;
        this.Blocks = Blocks;
        this.Calls = Calls;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.accounting = accounting;
    }
}
