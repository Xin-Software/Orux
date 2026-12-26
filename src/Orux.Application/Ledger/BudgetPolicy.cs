using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class BudgetPolicy(
    LedgerSession writer,
    Catalog Catalog,
    ExecutionLimits Limits,
    LedgerAccounting accounting) : Orux.Core.Messaging.IObjectiveQueue
{
}
