namespace Orux.Core.Storage;

/// <summary>Defines storage operations for relationship reviews.</summary>
public abstract class RelationshipReviewsMap
{
    /// <summary>Projects replay link data from relationship reviews.</summary>
    public sealed class ReplayLinkRow
    {
        /// <summary>Gets the confidence.</summary>
        public int? Confidence { get; init; }
        /// <summary>Gets the previous.</summary>
        public string Previous { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the basis.</summary>
        public string Basis { get; init; } = null!;
        /// <summary>Gets the evidence.</summary>
        public string Evidence { get; init; } = null!;
    }

    /// <summary>Projects reviews data from relationship reviews.</summary>
    public sealed class ReviewsRow
    {
        /// <summary>Gets the basis.</summary>
        public string? Basis { get; init; }
        /// <summary>Gets the confidence.</summary>
        public int? Confidence { get; init; }
        /// <summary>Gets the evidence.</summary>
        public string? Evidence { get; init; }
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the previous.</summary>
        public string Previous { get; init; } = null!;
        /// <summary>Gets the kind.</summary>
        public string Kind { get; init; } = null!;
    }

    /// <summary>Reads relationship reviews data for latest review.</summary>
    public abstract object? ReadLatestReview(long newer, long older);
    /// <summary>Reads relationship reviews data for reviews.</summary>
    public abstract List<ReviewsRow> ReadReviews(
        long seq,
        long olderSeq,
        long before,
        int limit);
    /// <summary>Returns replay link for relationship reviews.</summary>
    public abstract List<ReplayLinkRow> ReplayLink(
        string item,
        long newer,
        long older);
    /// <summary>Updates relationship reviews data for save assessment.</summary>
    public abstract int UpdateSaveAssessment(
        string item,
        long a,
        long b,
        int confidence,
        string basis,
        string evidence);
}
