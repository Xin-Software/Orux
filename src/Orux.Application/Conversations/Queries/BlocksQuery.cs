using static Orux.Application.Conversations.ConversationBlocks;

namespace Orux.Application.Conversations.Queries;

/// <summary>Requests blocks data.</summary>
public sealed record BlocksQuery(BrainReceipt Item, int Recent)
    : IQuery<object[]>;

internal sealed class BlocksHandler(
    IConversationReader conversationReader,
    ConversationReader ledger)
    : ISyncQueryHandler<BlocksQuery, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(BlocksQuery message, CancellationToken cancellation)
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
