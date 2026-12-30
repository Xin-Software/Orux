using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions : ISessionsProjection,
    ISessionStore
{
    private readonly ICommandBus commands;
    private readonly IContextStore contextData;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly Catalog Catalog;
    private readonly ISessionStateStore checkouts;

    internal LedgerSessions(
        ICommandBus commands,
        IContextStore contextData,
        IExecutionStore executionData,
        IQueryBus queries,
        Catalog Catalog,
        ISessionStateStore checkouts)
    {
        this.commands = commands;
        this.contextData = contextData;
        this.executionData = executionData;
        this.queries = queries;
        this.Catalog = Catalog;
        this.checkouts = checkouts;
    }
}
