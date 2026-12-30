using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Commitments;

/// <summary>Finds the obligation that prompted a review.</summary>
public sealed class CommitmentReviews(IQueryBus queries)
{
    /// <summary>Returns the review details.</summary>
    public object? ReviewDetails(string id) =>
        IsReview(id) ? queries.Get<PromisesQuery, object[]>(
            new PromisesQuery(ReviewId(id), Offset: 0, Limit: 100)).Require().Single() : null;
}
