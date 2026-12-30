using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class BudgetPolicy : IObjectiveQueue
{
    private readonly IBrainReader brainData;
    private readonly IExecutionChanges executionChanges;
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly IUsageStore usageData;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly LedgerAccounting accounting;

    internal BudgetPolicy(
        IBrainReader brainData,
        IExecutionChanges executionChanges,
        ICommandBus commands,
        IQueryBus queries,
        IUsageStore usageData,
        Catalog Catalog,
        ExecutionLimits Limits,
        LedgerAccounting accounting)
    {
        this.brainData = brainData;
        this.executionChanges = executionChanges;
        this.commands = commands;
        this.queries = queries;
        this.usageData = usageData;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.accounting = accounting;
    }
}
