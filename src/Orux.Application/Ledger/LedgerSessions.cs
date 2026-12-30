using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions : ISessionsProjection,
    ISessionStore
{
    private readonly ICommandBus commands;
    private readonly IContextStore contextData;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly ActiveRunRegistry Active;
    private readonly Func<LedgerBlockState> getBlocks;
    private readonly Func<BrainProfiles> getProfiles;
    private readonly Catalog Catalog;
    private readonly Func<LedgerRunLifecycle> getRuns;
    private readonly Func<LedgerToolOperations> getTools;
    private readonly ISessionStateStore checkouts;

    internal LedgerSessions(
        ICommandBus commands,
        IContextStore contextData,
        IExecutionStore executionData,
        IQueryBus queries,
        ActiveRunRegistry Active,
        Func<LedgerBlockState> getBlocks,
        Func<BrainProfiles> getProfiles,
        Catalog Catalog,
        Func<LedgerRunLifecycle> getRuns,
        Func<LedgerToolOperations> getTools,
        ISessionStateStore checkouts)
    {
        this.commands = commands;
        this.contextData = contextData;
        this.executionData = executionData;
        this.queries = queries;
        this.Active = Active;
        this.getBlocks = getBlocks;
        this.getProfiles = getProfiles;
        this.Catalog = Catalog;
        this.getRuns = getRuns;
        this.getTools = getTools;
        this.checkouts = checkouts;
    }

    private LedgerBlockState Blocks => getBlocks();
    private BrainProfiles Profiles => getProfiles();
    private LedgerRunLifecycle Runs => getRuns();
    private LedgerToolOperations Tools => getTools();
}
