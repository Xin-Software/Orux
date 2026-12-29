using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions : ISessionsProjection,
    ISessionStore
{
    private readonly LedgerSession writer;
    private readonly ActiveRunRegistry Active;
    private readonly Func<LedgerBlockState> getBlocks;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Func<WorkflowCalls> getCalls;
    private readonly Catalog Catalog;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly Func<LedgerToolOperations> getTools;
    private readonly ISessionStateStore checkouts;

    internal LedgerSessions(
        LedgerSession writer,
        ActiveRunRegistry Active,
        Func<LedgerBlockState> getBlocks,
        Func<BrainProfiles> getProfiles,
        Func<WorkflowCalls> getCalls,
        Catalog Catalog,
        Func<LedgerRunLifecycle> getRuns,
        Func<LedgerToolOperations> getTools,
        ISessionStateStore checkouts)
    {
        this.writer = writer;
        this.Active = Active;
        this.getBlocks = getBlocks;
        this.getProfiles = getProfiles;
        this.getCalls = getCalls;
        this.Catalog = Catalog;
        this.getRuns = getRuns;
        this.getTools = getTools;
        this.checkouts = checkouts;
    }

    private LedgerBlockState Blocks => getBlocks();
    private BrainProfiles Profiles => getProfiles();
    internal WorkflowCalls Calls => getCalls();
    private LedgerRunLifecycle Runs => getRuns();
    private LedgerToolOperations Tools => getTools();
}
