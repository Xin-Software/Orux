namespace Orux.Application.Workflows.Queries;

internal sealed record HaveQuestionsQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<bool>;

internal sealed class HaveQuestionsHandler(
    IInvocationReader invocationData,
    IInteractionReader questions)
    : ISyncQueryHandler<HaveQuestionsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HaveQuestionsQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(message.Visits.All(
            v => invocationData.IsWaiting(message.Run, v) ||
            questions.PendingQuestionId(message.Run, v) != null));
    }
}
