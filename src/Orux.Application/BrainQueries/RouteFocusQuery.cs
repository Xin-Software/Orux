using Orux.Core;

namespace Orux.Application.BrainQueries;

/// <summary>Requests route focus data.</summary>
public sealed record RouteFocusQuery(BrainReceipt Item)
    : IQuery<(string Id, string Objective)>;

internal sealed class RouteFocusHandler(
    ConversationTables conversationTables,
    LedgerStorage writer)
    : IQueryHandler<RouteFocusQuery, (string Id, string Objective)>
{
    /// <inheritdoc />
    public Result<(string Id, string Objective)> Handle(
        RouteFocusQuery message,
        CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
            return Result<(string Id, string Objective)>.Success(
                conversationTables.FocusPins.RouteFocus(item.EventId)
                .Select(r => (r.Focus, r.Objective)).Single());
    }
}
