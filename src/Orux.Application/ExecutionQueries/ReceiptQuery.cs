namespace Orux.Application.ExecutionQueries;

internal sealed record ReceiptQuery(string Run, string Visit)
    : IQuery<string?>;

internal sealed class ReceiptHandler(
    ILedgerReader db,
    ICheckpointReader ledger)
    : ISyncQueryHandler<ReceiptQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ReceiptQuery message, CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<string?>.Success(
                ledger.GetReceipt(message.Run, message.Visit));
    }
}
