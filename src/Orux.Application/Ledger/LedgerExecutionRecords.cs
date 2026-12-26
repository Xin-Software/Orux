using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerExecutionRecords(
    LedgerSession writer,
    LedgerBlockState Blocks,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    ExecutionLimits Limits,
    Func<LedgerRunLifecycle> getRuns,
    LedgerAccounting accounting) :
    IExecutionRecords
{
    internal WorkflowCalls Calls => getCalls();
    internal LedgerRunLifecycle Runs => getRuns();
}
