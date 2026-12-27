using static Orux.Application.Ledger.DiscoveryCycle;
using Orux.Core;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.DiscoveryQueries;

/// <summary>Requests link view data.</summary>
public sealed record LinkViewQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class LinkViewHandler(
    LedgerStorage writer,
    MemoryRecallIndex Memory,
    LedgerConversation Conversation,
    DiscoveryCycle ledger)
    : IQueryHandler<LinkViewQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(LinkViewQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            List<LinkTurn> turns = ledger.LinkTurns(item);
            if (turns.Count < 2)
                return Result<object?>.Success(null);
            var edges = new List<Relationship>();
            var history = new List<LinkReview>();
            foreach (LinkTurn newer in turns)
                foreach (LinkTurn older in turns.Where(t => t.Seq < newer.Seq))
                {
                    edges.AddRange(ledger.PairLinks(newer, older));
                    history.AddRange(Memory.RecentReviews(newer, older, turns));
                }
            IEnumerable<LinkTurn> ordered = turns.OrderBy(t => t.Seq);
            object? block = Conversation.DiscoveryBlock(item);
            return Result<object?>.Success(new { turns = ordered, edges, history, block });
        }
    }
}
