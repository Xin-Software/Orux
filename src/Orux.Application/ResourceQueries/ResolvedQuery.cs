namespace Orux.Application.ResourceQueries;

internal sealed record ResolvedQuery(string Owner, string Run)
    : IQuery<List<object>>;

internal sealed class ResolvedHandler(
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : IQueryHandler<ResolvedQuery, List<object>>
{
    /// <inheritdoc />
    public Result<List<object>> Handle(ResolvedQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<List<object>>.Success(executionTables.Resolutions.Resolved(message.Run)
                .Select(r => (object)new { type = r.Type, id = r.Id, revision = r.Revision })
                    .ToList());
        }
    }
}
