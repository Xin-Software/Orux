namespace Orux.Application.BrainQueries;

/// <summary>Requests route focus data.</summary>
public sealed record RouteFocusQuery(BrainReceipt Item)
    : IQuery<(string Id, string Objective)>;

internal sealed class RouteFocusHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<RouteFocusQuery, (string Id, string Objective)>
{
    /// <inheritdoc />
    public Result<(string Id, string Objective)> Handle(
        RouteFocusQuery message,
        CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (ledgerReader.Sync)
            return Result<(string Id, string Objective)>.Success(
                conversationReader.RouteFocus(item.EventId)
                .Select(r => (r.Focus, r.Objective)).Single());
    }
}
