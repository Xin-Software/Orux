using static Orux.Application.Ledger.MemoryRecallIndex;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.MemoryQueries;

/// <summary>Requests relationship history data.</summary>
public sealed record RelationshipHistoryQuery(
    string Newer,
    string Older,
    long Before)
    : IQuery<object>;

internal sealed class RelationshipHistoryHandler(
    ConversationTables conversationTables,
    LedgerStorage writer,
    MemoryRecallIndex ledger)
    : IQueryHandler<RelationshipHistoryQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RelationshipHistoryQuery message, CancellationToken cancellation)
    {
        string newer = message.Newer;
        string older = message.Older;
        lock (writer.Sync)
        {
            var pair =
                conversationTables.DialogueTurns.RelationshipHistory(newer, older).Select(r => new
                {
                    A = new LinkTurn(r.Seq, newer, "", null),
                    B = new LinkTurn(r.RelatedSeq, older, "", null),
                    Thread = r.Thread,
                    Route = r.Route,
                }).SingleOrDefault();
            if (pair == null)
                return Result<object>.Success(Array.Empty<LinkReview>());
            bool Visible(string id) => conversationTables.DialogueTurns.ReadRelationshipHistory(
                                pair.Thread,
                                pair.Route,
                                id) != null;
            if (!Visible(newer) || !Visible(older))
                return Result<object>.Success(Array.Empty<LinkReview>());
            return Result<object>.Success(
                ledger.ReadReviews(pair.A, pair.B, Visible, message.Before, 16));
        }
    }
}
