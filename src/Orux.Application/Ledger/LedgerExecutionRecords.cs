using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerExecutionRecords :
    IExecutionRecords
{
    private readonly LedgerSession writer;
    private readonly LedgerBlockState Blocks;
    private readonly Func<WorkflowCalls> getCalls;
    private readonly Catalog Catalog;
    private readonly ExecutionLimits Limits;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly LedgerAccounting accounting;

    internal LedgerExecutionRecords(
        LedgerSession writer,
        LedgerBlockState Blocks,
        Func<WorkflowCalls> getCalls,
        Catalog Catalog,
        ExecutionLimits Limits,
        Func<LedgerRunLifecycle> getRuns,
        LedgerAccounting accounting)
    {
        this.writer = writer;
        this.Blocks = Blocks;
        this.getCalls = getCalls;
        this.Catalog = Catalog;
        this.Limits = Limits;
        this.getRuns = getRuns;
        this.accounting = accounting;
    }

    internal WorkflowCalls Calls => getCalls();
    internal LedgerRunLifecycle Runs => getRuns();
}
