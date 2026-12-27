namespace Orux.Application.WorkflowQueries;

internal sealed record HaveQuestionsQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<bool>;

internal sealed class HaveQuestionsHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerBlockState ledger)
    : ISyncQueryHandler<HaveQuestionsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HaveQuestionsQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<bool>.Success(message.Visits.All(
                v => ledger.Calls.Waiting(message.Run, v) ||
                executionReader.PendingQuestionId(message.Run, v) != null));
    }
}
