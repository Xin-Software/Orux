using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerBlockState(
    LedgerSession writer,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<LedgerExecutionRecords> getRecords,
    Func<LedgerRunLifecycle> getRuns,
    LedgerSessions Sessions,
    LedgerToolOperations Tools,
    bool captureEvidence) :
    ICheckpoints,
    IBlockState
{
    internal WorkflowCalls Calls => getCalls();
    internal LedgerExecutionRecords Records => getRecords();
    internal LedgerRunLifecycle Runs => getRuns();
}
