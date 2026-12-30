using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations : IToolOperationsProjection,
    IToolOperations,
    ICommandRequests,
    ICommandCredentials,
    IBrainGuidance
{
    private readonly ICommandBus commands;
    private readonly IDispatchStore dispatchData;
    private readonly IQueryBus queries;
    private readonly IBrainGuidance Guidance;
    private readonly Catalog Catalog;
    private readonly LedgerSessions Sessions;
    private readonly ResourceAccess resourceAccess;
    private readonly ShellRequests shellRequests;
    private readonly ResourceGrants resourceGrants;

    internal LedgerToolOperations(
        ICommandBus commands,
        IDispatchStore dispatchData,
        IQueryBus queries,
        IBrainGuidance Guidance,
        Catalog Catalog,
        LedgerSessions Sessions,
        ResourceAccess resourceAccess,
        ShellRequests shellRequests,
        ResourceGrants resourceGrants)
    {
        this.commands = commands;
        this.dispatchData = dispatchData;
        this.queries = queries;
        this.Guidance = Guidance;
        this.Catalog = Catalog;
        this.Sessions = Sessions;
        this.resourceAccess = resourceAccess;
        this.shellRequests = shellRequests;
        this.resourceGrants = resourceGrants;
    }
}
