namespace Orux.Application.BrainQueries;

/// <summary>Requests has explicit route data.</summary>
public sealed record HasExplicitRouteQuery(string EventId)
    : IQuery<bool>;

internal sealed class HasExplicitRouteHandler(
    HasExplicitRouteReader reader) : IQueryHandler<HasExplicitRouteQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasExplicitRouteQuery query, CancellationToken cancellation) =>
        Result<bool>.Success(reader.Read(query));
}

internal sealed class HasExplicitRouteReader(ConversationTables conversationTables,
    LedgerStorage writer)
{
    internal bool Read(HasExplicitRouteQuery message)
    {
        string eventId = message.EventId;
        lock (writer.Sync)
            return conversationTables.FocusPins.ReadHasExplicitRoute(eventId) != null;
    }
}
