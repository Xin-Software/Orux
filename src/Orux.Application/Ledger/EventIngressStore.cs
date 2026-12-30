namespace Orux.Application.Ledger;

public sealed partial class EventIngressStore
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;

    internal EventIngressStore(
        ICommandBus commands,
        IQueryBus queries)
    {
        this.commands = commands;
        this.queries = queries;
    }
}
