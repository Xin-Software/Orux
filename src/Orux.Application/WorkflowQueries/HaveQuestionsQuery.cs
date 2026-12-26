namespace Orux.Application.WorkflowQueries;

internal sealed record HaveQuestionsQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<bool>;

internal sealed class HaveQuestionsHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerBlockState ledger)
    : IQueryHandler<HaveQuestionsQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(HaveQuestionsQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<bool>.Success(message.Visits.All(
                v => ledger.Calls.Waiting(message.Run, v) ||
                executionTables.BlockQuestions.ReadHaveQuestions(message.Run, v) != null));
    }
}
