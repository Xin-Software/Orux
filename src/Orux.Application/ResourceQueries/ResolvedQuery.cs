namespace Orux.Application.ResourceQueries;

internal sealed record ResolvedQuery(string Owner, string Run)
    : IQuery<List<object>>;

internal sealed class ResolvedHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerToolOperations ledger)
    : ISyncQueryHandler<ResolvedQuery, List<object>>
{
    /// <inheritdoc />
    public Result<List<object>> Handle(ResolvedQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
        {
            ledger.Runs.Get(message.Owner, message.Run);
            return Result<List<object>>.Success(executionReader.Resolved(message.Run)
                .Select(r => (object)new { type = r.Type, id = r.Id, revision = r.Revision })
                    .ToList());
        }
    }
}
