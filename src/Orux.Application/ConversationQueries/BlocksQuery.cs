using static Orux.Application.Ledger.LedgerConversation;

namespace Orux.Application.ConversationQueries;

/// <summary>Requests blocks data.</summary>
public sealed record BlocksQuery(BrainReceipt Item, int Recent)
    : IQuery<object[]>;

internal sealed class BlocksHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader,
    LedgerConversation ledger)
    : ISyncQueryHandler<BlocksQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(BlocksQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            string thread = message.Item.ConversationId;
            string? route = ledger.Route(message.Item.EventId);
            long count = (long)conversationReader.ReadBlocks(thread, route)!;
            long end = (count - message.Recent) / BlockSize * BlockSize;
            var blocks = new List<object>();
            while (end >= BlockSize && blocks.Count < 6)
            {
                long size = BlockSize;
                if (blocks.Count > 0)
                    while (end % (size * 2) == 0)
                        size *= 2;
                List<Extract> sources = ledger.ExtractBlock(thread, route, end, size);
                blocks.Add(new { start = end - size + 1, end, sources });
                end -= size;
            }
            blocks.Reverse();
            return Result<object[]>.Success(blocks.ToArray());
        }
    }
}
