using Orux.Core;

namespace Orux.Application.ConversationQueries;

/// <summary>Requests recent turns data.</summary>
public sealed record RecentTurnsQuery(
    BrainReceipt Item,
    int Limit,
    int Remaining)
    : IQuery<object[]>;

internal sealed class RecentTurnsHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader,
    LedgerConversation ledger)
    : ISyncQueryHandler<RecentTurnsQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(RecentTurnsQuery message, CancellationToken cancellation)
    {
        int remaining = message.Remaining;
        lock (ledgerReader.Sync)
        {
            string? route = ledger.Route(message.Item.EventId);
            var turns = new List<object>();
            foreach (var turn in conversationReader.RecentTurns(
                                message.Item.ConversationId,
                                route,
                                message.Limit).Select(row => new
                                {
                                    eventId = row.Event,
                                    message = row.Message,
                                    reply = row.Reply,
                                }))
            {
                remaining -= Capacity.SerializedSize(turn) + 1;
                if (remaining < 0)
                    break;
                turns.Add(turn);
            }
            turns.Reverse();
            return Result<object[]>.Success(turns.ToArray());
        }
    }
}
