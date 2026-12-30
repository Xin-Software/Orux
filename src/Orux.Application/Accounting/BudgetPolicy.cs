using Orux.Core;

namespace Orux.Application.Accounting;

/// <summary>Applies the resource allowance to objectives and work admission.</summary>
public sealed partial class BudgetPolicy : IObjectiveQueue
{
    private readonly IBrainReader brainData;
    private readonly IExecutionChanges executionChanges;
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly IUsageStore usageData;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly OperatingAllowance accounting;
    private readonly AccountingReader accountingReader;

    internal BudgetPolicy(
        IBrainReader brainData,
        IExecutionChanges executionChanges,
        ICommandBus commands,
        IQueryBus queries,
        IUsageStore usageData,
        Catalog Catalog,
        ExecutionLimits Limits,
        OperatingAllowance accounting,
        AccountingReader accountingReader)
    {
        this.brainData = brainData;
        this.executionChanges = executionChanges;
        this.commands = commands;
        this.queries = queries;
        this.usageData = usageData;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.accounting = accounting;
        this.accountingReader = accountingReader;
    }
}
