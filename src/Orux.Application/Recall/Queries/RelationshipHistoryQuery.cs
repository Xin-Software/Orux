using static Orux.Application.Recall.RelationshipHistory;
using static Orux.Application.Exploration.LinkRevision;

namespace Orux.Application.Recall.Queries;

/// <summary>Requests relationship history data.</summary>
public sealed record RelationshipHistoryQuery(
    string Newer,
    string Older,
    long Before)
    : IQuery<object>;

internal sealed class RelationshipHistoryHandler(
    IConversationReader conversationReader,
    RecallIndexReader ledger)
    : ISyncQueryHandler<RelationshipHistoryQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(RelationshipHistoryQuery message, CancellationToken cancellation)
    {
        string newer = message.Newer;
        string older = message.Older;
        var pair =
            conversationReader.RelationshipHistory(newer, older).Select(r => new
            {
                A = new LinkTurn(r.Seq, newer, "", null),
                B = new LinkTurn(r.RelatedSeq, older, "", null),
                Thread = r.Thread,
                Route = r.Route,
            }).SingleOrDefault();
        if (pair == null)
            return Result<object>.Success(Array.Empty<LinkReview>());
        bool Visible(string id) => conversationReader.HasDialogueTurn(
                            pair.Thread,
                            pair.Route,
                            id);
        if (!Visible(newer) || !Visible(older))
            return Result<object>.Success(Array.Empty<LinkReview>());
        return Result<object>.Success(
            ledger.ReadReviews(pair.A, pair.B, Visible, message.Before, 16));
    }
}
