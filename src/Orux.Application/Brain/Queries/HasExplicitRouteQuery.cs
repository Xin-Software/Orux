namespace Orux.Application.Brain.Queries;

/// <summary>Requests has explicit route data.</summary>
public sealed record HasExplicitRouteQuery(string EventId)
    : IQuery<bool>;

internal sealed class HasExplicitRouteHandler(
    HasExplicitRouteReader reader) : ISyncQueryHandler<HasExplicitRouteQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HasExplicitRouteQuery query, CancellationToken cancellation) =>
        Result<bool>.Success(reader.Read(query));
}

internal sealed class HasExplicitRouteReader(IConversationReader conversationReader)
{
    internal bool Read(HasExplicitRouteQuery message)
    {
        string eventId = message.EventId;
        return conversationReader.HasExplicitRoute(eventId);
    }
}
