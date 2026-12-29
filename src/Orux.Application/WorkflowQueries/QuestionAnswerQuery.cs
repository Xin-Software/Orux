namespace Orux.Application.WorkflowQueries;

internal sealed record QuestionAnswerQuery(string Visit)
    : IQuery<string>;

internal sealed class QuestionAnswerHandler(
    IExecutionReader executionReader)
    : ISyncQueryHandler<QuestionAnswerQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(QuestionAnswerQuery message, CancellationToken cancellation)
    {
        string visit = message.Visit;
        return Result<string>.Success(
            executionReader.ReadQuestionAnswer(visit)
            ?? throw new InvalidDataException("pending_answer"));
    }
}
