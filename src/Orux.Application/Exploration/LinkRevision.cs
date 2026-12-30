using static Orux.Application.Recall.RelationshipHistory;
using Orux.Core;

namespace Orux.Application.Exploration;

internal sealed class LinkRevision(
    IRelationshipStore relationshipData,
    RelationshipHistory Memory)
{
    internal sealed record LinkTurn(long Seq, string Event, string Message, string? Reply);

    internal object ChangeLink(
        BrainReceipt item,
        LinkTurn newer,
        LinkTurn older,
        string previous,
        string kind,
        LinkAssessment? review)
    {
        long a = newer.Seq;
        long b = older.Seq;
        if (relationshipData.IsOperatorLink(a, b))
            throw new ApiError(409, "operator_relationship");
        long? receipt = Memory.ReplayLink(item.Text, a, b, previous, kind, review);
        if (receipt != null)
            return new { recorded = kind, revision = receipt, replay = true };
        ExchangeLink current = relationshipData.Load(a, b);
        if (!current.Matches(previous, review?.ExpectedRevision))
            throw new ApiError(409, "relationship_conflict");
        if (!current.CanChangeTo(kind))
            throw new ApiError(422, "invalid_relationship");
        relationshipData.Save(current, kind, item.Text, item.RunId);
        if (review != null)
            Memory.SaveAssessment(item.Text, a, b, review);
        return new { recorded = kind, revision = Memory.LatestReview(a, b), replay = false };
    }
}
