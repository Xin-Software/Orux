namespace Orux.Application.WorkflowQueries;

internal sealed record QuestionAnswerQuery(string Visit)
    : IQuery<string>;

internal sealed class QuestionAnswerHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<QuestionAnswerQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(QuestionAnswerQuery message, CancellationToken cancellation)
    {
        string visit = message.Visit;
        lock (writer.Sync)
            return Result<string>.Success(
                executionTables.BlockQuestions.ReadQuestionAnswer(visit) as string
                ?? throw new InvalidDataException("pending_answer"));
    }
}
