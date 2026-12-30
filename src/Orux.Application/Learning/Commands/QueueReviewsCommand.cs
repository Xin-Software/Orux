using static Orux.Application.Commitments.ReviewQueue;

namespace Orux.Application.Learning.Commands;

internal sealed record QueueReviewsCommand(
    List<DueReview> Due,
    string Now)
    : ICommand<int>;

internal sealed class QueueReviewsHandler(ReviewQueue ledger)
    : ISyncCommandHandler<QueueReviewsCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(QueueReviewsCommand message, CancellationToken cancellation)
    {
        foreach (DueReview item in message.Due)
            ledger.QueueReview(item, message.Now);
        return Result<int>.Success(message.Due.Count);
    }
}
