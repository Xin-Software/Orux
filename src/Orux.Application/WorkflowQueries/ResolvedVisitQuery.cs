namespace Orux.Application.WorkflowQueries;

internal sealed record ResolvedVisitQuery(
    string Run,
    IEnumerable<string> Visits)
    : IQuery<string?>;

internal sealed class ResolvedVisitHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerBlockState ledger)
    : ISyncQueryHandler<ResolvedVisitQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ResolvedVisitQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<string?>.Success(message.Visits.FirstOrDefault(
                v => ledger.Calls.Ready(message.Run, v) ||
                executionReader.ReadResolvedVisit(v, message.Run) != null));
    }
}
