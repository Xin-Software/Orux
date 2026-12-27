namespace Orux.Application.WorkflowQueries;

internal sealed record QuestionAnswerQuery(string Visit)
    : IQuery<string>;

internal sealed class QuestionAnswerHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<QuestionAnswerQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(QuestionAnswerQuery message, CancellationToken cancellation)
    {
        string visit = message.Visit;
        lock (ledgerReader.Sync)
            return Result<string>.Success(
                executionReader.ReadQuestionAnswer(visit) as string
                ?? throw new InvalidDataException("pending_answer"));
    }
}
