using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerBlockState :
    ICheckpoints,
    IBlockState
{
    private readonly LedgerSession writer;
    private readonly Func<WorkflowCalls> getCalls;
    private readonly Catalog Catalog;
    private readonly Func<LedgerExecutionRecords> getRecords;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly LedgerSessions Sessions;
    private readonly LedgerToolOperations Tools;
    private readonly bool captureEvidence;

    internal LedgerBlockState(
        LedgerSession writer,
        Func<WorkflowCalls> getCalls,
        Catalog Catalog,
        Func<LedgerExecutionRecords> getRecords,
        Func<LedgerRunLifecycle> getRuns,
        LedgerSessions Sessions,
        LedgerToolOperations Tools,
        bool captureEvidence)
    {
        this.writer = writer;
        this.getCalls = getCalls;
        this.Catalog = Catalog;
        this.getRecords = getRecords;
        this.getRuns = getRuns;
        this.Sessions = Sessions;
        this.Tools = Tools;
        this.captureEvidence = captureEvidence;
    }

    internal WorkflowCalls Calls => getCalls();
    internal LedgerExecutionRecords Records => getRecords();
    internal LedgerRunLifecycle Runs => getRuns();
}
