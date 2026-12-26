using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerSessions(
    LedgerSession writer,
    ActiveRunRegistry Active,
    Func<LedgerBlockState> getBlocks,
    Func<BrainProfiles> getProfiles,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<LedgerRunLifecycle> getRuns,
    Func<LedgerToolOperations> getTools,
    SessionCheckouts checkouts) :
    ISessionStore
{
    private LedgerBlockState Blocks => getBlocks();
    private BrainProfiles Profiles => getProfiles();
    internal WorkflowCalls Calls => getCalls();
    private LedgerRunLifecycle Runs => getRuns();
    private LedgerToolOperations Tools => getTools();
}
