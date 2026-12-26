namespace Orux.Application.WorkflowQueries;

internal sealed record ResolvedVisitQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<string?>;

internal sealed class ResolvedVisitHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerBlockState ledger)
    : IQueryHandler<ResolvedVisitQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ResolvedVisitQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<string?>.Success(message.Visits.FirstOrDefault(
                v => ledger.Calls.Ready(message.Run, v) ||
                executionTables.BlockQuestions.ReadResolvedVisit(v, message.Run) != null));
    }
}
