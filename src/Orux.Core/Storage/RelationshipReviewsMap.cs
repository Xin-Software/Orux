namespace Orux.Core.Storage;

internal abstract class RelationshipReviewsMap
{
    internal sealed class ReplayLinkRow
    {
        internal int? Confidence { get; init; }
        internal string Previous { get; init; } = null!;
        internal string Kind { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Basis { get; init; } = null!;
        internal string Evidence { get; init; } = null!;
    }

    internal sealed class ReviewsRow
    {
        internal string? Basis { get; init; }
        internal int? Confidence { get; init; }
        internal string? Evidence { get; init; }
        internal long Revision { get; init; }
        internal string Previous { get; init; } = null!;
        internal string Kind { get; init; } = null!;
    }

    internal abstract object? ReadLatestReview(long newer, long older);
    internal abstract List<ReviewsRow> ReadReviews(
        long seq,
        long olderSeq,
        long before,
        int limit);
    internal abstract List<ReplayLinkRow> ReplayLink(
        string item,
        long newer,
        long older);
    internal abstract int UpdateSaveAssessment(
        string item,
        long a,
        long b,
        int confidence,
        string basis,
        string evidence);
}
