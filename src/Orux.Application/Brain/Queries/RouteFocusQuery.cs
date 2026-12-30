namespace Orux.Application.Brain.Queries;

/// <summary>Requests route focus data.</summary>
public sealed record RouteFocusQuery(BrainReceipt Item)
    : IQuery<(string Id, string Objective)>;

internal sealed class RouteFocusHandler(
    IConversationReader conversationReader)
    : ISyncQueryHandler<RouteFocusQuery, (string Id, string Objective)>
{
    /// <inheritdoc />
    public Result<(string Id, string Objective)> Handle(
        RouteFocusQuery message,
        CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        return Result<(string Id, string Objective)>.Success(
            conversationReader.Focus(item));
    }
}

internal static class FocusLookup
{
    internal static (string Id, string Objective) Focus(
        this IConversationReader reader,
        BrainReceipt item) =>
        reader.RouteFocus(item.EventId).Select(r => (r.Focus, r.Objective)).Single();
}
