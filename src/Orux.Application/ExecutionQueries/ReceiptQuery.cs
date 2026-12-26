namespace Orux.Application.ExecutionQueries;

internal sealed record ReceiptQuery(string Run, string Visit)
    : IQuery<string?>;

internal sealed class ReceiptHandler(
    LedgerStorage db,
    CheckpointStore ledger)
    : IQueryHandler<ReceiptQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(ReceiptQuery message, CancellationToken cancellation)
    {
        lock (db.Sync)
            return Result<string?>.Success(
                ledger.OperationReceipts.GetReceipt(message.Run, message.Visit) as string);
    }
}
