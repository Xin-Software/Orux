namespace Orux.Application.Workflows.Queries;

internal sealed record QuestionAnswerQuery(string Visit)
    : IQuery<string>;

internal sealed class QuestionAnswerHandler(
    IInteractionReader questions)
    : ISyncQueryHandler<QuestionAnswerQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(QuestionAnswerQuery message, CancellationToken cancellation)
    {
        string visit = message.Visit;
        return Result<string>.Success(
            questions.ReadQuestionAnswer(visit)
            ?? throw new InvalidDataException("pending_answer"));
    }
}
