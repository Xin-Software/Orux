namespace Orux.Application.WorkflowQueries;

internal sealed record HaveQuestionsQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<bool>;

internal sealed class HaveQuestionsHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<HaveQuestionsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HaveQuestionsQuery message, CancellationToken cancellation)
    {
        return Result<bool>.Success(message.Visits.All(
            v => executionReader.IsWaiting(message.Run, v) ||
            executionReader.PendingQuestionId(message.Run, v) != null));
    }
}
