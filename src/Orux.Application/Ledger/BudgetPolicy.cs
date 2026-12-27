using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class BudgetPolicy : IObjectiveQueue
{
    private readonly LedgerSession writer;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly LedgerAccounting accounting;

    internal BudgetPolicy(
        LedgerSession writer,
        Catalog Catalog,
        ExecutionLimits Limits,
        LedgerAccounting accounting)
    {
        this.writer = writer;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.accounting = accounting;
    }

}
