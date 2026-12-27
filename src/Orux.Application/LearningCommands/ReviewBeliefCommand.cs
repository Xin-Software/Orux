using static Orux.Application.Ledger.BeliefRevision;
using Orux.Core;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the review belief operation.</summary>
public sealed record ReviewBeliefCommand(
    string Topic,
    string Id,
    string Decision)
    : ICommand<object>;

internal sealed class ReviewBeliefHandler(
    BeliefsReader beliefsReader,
    ConversationTables conversationTables)
    : ICommandHandler<ReviewBeliefCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ReviewBeliefCommand message, CancellationToken cancellation)
    {
        string topic = message.Topic;
        string decision = message.Decision;
        if (decision is not ("approve" or "reject"))
            throw new ApiError(422, "invalid_decision");
        if (decision == "approve")
            conversationTables.BrainBeliefs.UpdateReviewBeliefDecision(topic);
        if (conversationTables.BrainBeliefs.UpdateReviewBelief(
                decision == "approve" ? "approved" : "rejected",
                topic,
                LearningPrefix + message.Id) != 1)
            throw new ApiError(409, "belief_changed");
        return Result<object>.Success(beliefsReader.Read(new BeliefsQuery(topic, 0))[0]);
    }
}
