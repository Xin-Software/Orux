using static Orux.Application.Recall.RelationshipHistory;
using static Orux.Application.Exploration.LinkRevision;
using static Orux.Application.Recall.ExchangeTraversal;

namespace Orux.Application.Exploration.Queries;

/// <summary>Requests link view data.</summary>
public sealed record LinkViewQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class LinkViewHandler(
    RecallIndexReader Memory,
    ConversationReader Conversation,
    DiscoveryCycleReader ledger)
    : ISyncQueryHandler<LinkViewQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(LinkViewQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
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
